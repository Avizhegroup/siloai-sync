using System.ComponentModel;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using SiloAI.Application.Shared.Features;
using SiloAI.Mcp.Services;

namespace SiloAI.Mcp.Tools;

/// <summary>One retrieved passage, shaped for an LLM to read and cite.</summary>
public sealed record KnowledgeSnippet(
    string FileName,
    string? Category,
    int ChunkIndex,
    double Similarity,
    string Content,
    Guid DocumentId);

public sealed record KnowledgeSearchResult(string Query, int Count, string Note, IReadOnlyList<KnowledgeSnippet> Results);

public sealed record KnowledgeChunk(int ChunkIndex, string Content);

public sealed record KnowledgeDocumentPage(
    Guid DocumentId,
    string FileName,
    string? Category,
    string? Tags,
    int TotalChunks,
    int StartChunk,
    int ReturnedChunks,
    bool HasMore,
    IReadOnlyList<KnowledgeChunk> Chunks);

/// <summary>
/// MCP tools that let an LLM client (Claude, ChatGPT, Copilot, ...) search the SiloAI RAG knowledge
/// base. They are thin wrappers over the existing SiloAI API (see <see cref="SiloKnowledgeClient"/>),
/// so retrieval, workspace / related-account isolation and instructions stay exactly as in the chat
/// pipeline. Tool name, scope handling and the 1–20 result clamp mirror the in-app search tool
/// (<c>RagSearchToolFactory</c>).
/// </summary>
[McpServerToolType]
public sealed class KnowledgeBaseTools(SiloKnowledgeClient client, ILogger<KnowledgeBaseTools> logger)
{
    private const int MaxResults = 20;
    private const int DefaultResults = 5;
    private const int MaxChunksPerPage = 50;

    [McpServerTool(Name = "search_knowledge_base", Title = "Search knowledge base", ReadOnly = true, Idempotent = true)]
    [Description(
        "Searches the SiloAI knowledge base (the company's uploaded documents) with a semantic query and " +
        "returns the most relevant passages, each with its source file name and a similarity score " +
        "(higher = more relevant). Use it whenever a question may be answered by the company's own " +
        "documents; answer only from the returned passages and cite the file name. Prefer a focused, " +
        "specific query over the user's raw message. If nothing relevant comes back, say so instead of guessing.")]
    public async Task<KnowledgeSearchResult> SearchKnowledgeBase(
        [Description("What to look for, in natural language (any language the documents are written in).")] string query,
        [Description("How many passages to return, 1-20. Default 5.")] int? resultCount = null,
        [Description("Optional document type filter: GeneralChat, Report, PageAgent or Support. Leave empty to search all.")] string? docType = null,
        [Description("Optional partition key to narrow the search to one group of documents. Leave empty unless you were told a key.")] string? key = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new McpException("'query' is required.");

        var started = System.Diagnostics.Stopwatch.GetTimestamp();

        var hits = await client.SearchAsync(new RagSearchRequest
        {
            Query = query.Trim(),
            TopK = Math.Clamp(resultCount ?? DefaultResults, 1, MaxResults),
            DocType = ParseDocType(docType),
            Key = string.IsNullOrWhiteSpace(key) ? null : key.Trim()
        }, cancellationToken);

        var snippets = hits
            .Select(h => new KnowledgeSnippet(
                h.FileName, h.Category, h.ChunkIndex, Math.Round(h.Similarity, 4), h.Content, h.DocumentId))
            .ToList();

        logger.LogInformation(
            "search_knowledge_base returned {ResultCount} passages from {DocumentCount} documents (top similarity {TopSimilarity}) " +
            "for a {QueryLength}-character query in {ElapsedMs:0} ms",
            snippets.Count, snippets.Select(s => s.DocumentId).Distinct().Count(),
            snippets.Count == 0 ? null : snippets.Max(s => s.Similarity),
            query.Trim().Length, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);

        return new KnowledgeSearchResult(
            query.Trim(),
            snippets.Count,
            snippets.Count == 0
                ? "No passages found. Tell the user the knowledge base has nothing on this."
                : "Answer only from these passages and cite fileName. Use read_knowledge_document with a documentId for more context.",
            snippets);
    }

    [McpServerTool(Name = "read_knowledge_document", Title = "Read knowledge document", ReadOnly = true, Idempotent = true)]
    [Description(
        "Reads the text of one knowledge-base document, chunk by chunk, in order. Use it after " +
        "search_knowledge_base when a passage needs its surrounding context: pass the documentId from a " +
        "search result. Long documents are paged: continue with startChunk until hasMore is false.")]
    public async Task<KnowledgeDocumentPage> ReadKnowledgeDocument(
        [Description("The documentId returned by search_knowledge_base.")] string documentId,
        [Description("Index of the first chunk to return (0-based). Default 0.")] int startChunk = 0,
        [Description("How many chunks to return, 1-50. Default 20.")] int chunkCount = 20,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(documentId, out var id))
            throw new McpException("'documentId' must be the GUID returned by search_knowledge_base.");

        var document = await client.GetDocumentAsync(id, cancellationToken);

        if (document is null)
        {
            logger.LogInformation("read_knowledge_document: document {DocumentId} not found or not available to the caller", id);
            throw new McpException("That document does not exist or is not available to you.");
        }

        var start = Math.Max(0, startChunk);
        var take = Math.Clamp(chunkCount, 1, MaxChunksPerPage);

        var ordered = document.Chunks.OrderBy(c => c.ChunkIndex).ToList();
        var page = ordered.Skip(start).Take(take)
            .Select(c => new KnowledgeChunk(c.ChunkIndex, c.Content))
            .ToList();

        logger.LogInformation(
            "read_knowledge_document returned chunks {StartChunk}..{EndChunk} of {TotalChunks} of document {DocumentId}",
            start, start + page.Count - 1, ordered.Count, document.Id);

        return new KnowledgeDocumentPage(
            document.Id,
            document.OriginalFileName,
            document.Category,
            document.Tags,
            ordered.Count,
            start,
            page.Count,
            start + page.Count < ordered.Count,
            page);
    }

    /// <summary>
    /// Only the document types that hold RAG documents can be filtered on; the image types have
    /// instructions but no documents (see docs/RAG-Chat-Guide.md, "Document types").
    /// </summary>
    private static RagDocType? ParseDocType(string? docType)
    {
        if (string.IsNullOrWhiteSpace(docType))
            return null;

        if (Enum.TryParse<RagDocType>(docType.Trim(), ignoreCase: true, out var parsed)
            && Enum.IsDefined(parsed)
            && parsed is not (RagDocType.ImageGeneration or RagDocType.ImageAnalysis or RagDocType.ImageOCR))
        {
            return parsed;
        }

        throw new McpException("'docType' must be one of: GeneralChat, Report, PageAgent, Support (or empty).");
    }
}
