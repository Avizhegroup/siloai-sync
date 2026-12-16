using System.ComponentModel;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using SiloAI.Application.Shared.Features;
using SiloAI.Mcp.Options;
using SiloAI.Mcp.Services;

namespace SiloAI.Mcp.Tools;

/// <summary>
/// The two tools ChatGPT looks for in a read-only knowledge connector (deep research, company knowledge):
/// <c>search(query)</c> returns <c>{"results":[{id,title,url,text}]}</c> as one JSON text item and
/// <c>fetch(id)</c> returns <c>{id,title,text,url,metadata}</c>. They are thin wrappers over the same
/// SiloAI client as <see cref="KnowledgeBaseTools"/>; Claude and Copilot simply see two more read-only tools.
/// Disable them with <c>Mcp:EnableChatGptTools=false</c>.
/// </summary>
[McpServerToolType]
public sealed class ChatGptCompatibilityTools(
    SiloKnowledgeClient client,
    IOptions<SiloApiOptions> apiOptions,
    ILogger<ChatGptCompatibilityTools> logger)
{
    private const int SearchResults = 10;
    private const int SnippetLength = 500;
    private const int MaxDocumentCharacters = 200_000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [McpServerTool(Name = "search", Title = "Search", ReadOnly = true, Idempotent = true)]
    [Description(
        "Searches the company's SiloAI knowledge base. Returns a JSON object {\"results\":[{\"id\",\"title\",\"url\",\"text\"}]} " +
        "with the best matching documents (text is a short excerpt). Use fetch with an id to read a whole document.")]
    public async Task<string> Search(
        [Description("Natural-language search query.")] string query,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new McpException("'query' is required.");

        var started = System.Diagnostics.Stopwatch.GetTimestamp();

        var hits = await client.SearchAsync(
            new RagSearchRequest { Query = query.Trim(), TopK = SearchResults }, cancellationToken);

        var results = hits
            .GroupBy(h => h.DocumentId)
            .Select(g => g.OrderByDescending(h => h.Similarity).First())
            .OrderByDescending(h => h.Similarity)
            .Select(h => new
            {
                id = h.DocumentId.ToString(),
                title = h.FileName,
                url = DocumentUrl(h.DocumentId),
                text = Excerpt(h.Content)
            })
            .ToList();

        logger.LogInformation(
            "search returned {ResultCount} documents for a {QueryLength}-character query in {ElapsedMs:0} ms",
            results.Count, query.Trim().Length, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);

        return JsonSerializer.Serialize(new { results }, Json);
    }

    [McpServerTool(Name = "fetch", Title = "Fetch document", ReadOnly = true, Idempotent = true)]
    [Description(
        "Retrieves the full text of one knowledge-base document by the id returned from search. " +
        "Returns a JSON object {\"id\",\"title\",\"text\",\"url\",\"metadata\"}.")]
    public async Task<string> Fetch(
        [Description("The id returned by search.")] string id,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(id, out var documentId))
            throw new McpException("'id' must be an id returned by search.");

        var document = await client.GetDocumentAsync(documentId, cancellationToken);

        if (document is null)
        {
            logger.LogInformation("fetch: document {DocumentId} not found or not available to the caller", documentId);
            throw new McpException("That document does not exist or is not available to you.");
        }

        var text = new StringBuilder();

        foreach (var chunk in document.Chunks.OrderBy(c => c.ChunkIndex))
        {
            if (text.Length > 0)
                text.Append("\n\n");

            text.Append(chunk.Content);

            if (text.Length >= MaxDocumentCharacters)
            {
                text.Length = MaxDocumentCharacters;
                text.Append("\n\n[truncated]");
                break;
            }
        }

        logger.LogInformation(
            "fetch returned document {DocumentId} ({ChunkCount} chunks, {TextLength} characters)",
            document.Id, document.Chunks.Count, text.Length);

        return JsonSerializer.Serialize(new
        {
            id = document.Id.ToString(),
            title = document.OriginalFileName,
            text = text.ToString(),
            url = DocumentUrl(document.Id),
            metadata = new { category = document.Category, tags = document.Tags, chunkCount = document.Chunks.Count }
        }, Json);
    }

    private string DocumentUrl(Guid documentId)
        => $"{apiOptions.Value.BaseUrl.TrimEnd('/')}/api/rag/documents/{documentId}";

    private static string Excerpt(string content)
        => content.Length <= SnippetLength ? content : content[..SnippetLength] + "…";
}
