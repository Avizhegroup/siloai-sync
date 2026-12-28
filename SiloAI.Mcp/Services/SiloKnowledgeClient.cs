using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using SiloAI.Application.Shared.Features;
using SiloAI.Mcp.Options;

namespace SiloAI.Mcp.Services;

/// <summary>
/// Calls the existing SiloAI RAG endpoints (<c>POST api/rag/documents/search</c> and
/// <c>GET api/rag/documents/{id}</c>) on behalf of the MCP caller.
///
/// The MCP server holds no data and no business rules of its own: authentication, workspace /
/// related-account isolation and the vector search all stay in SiloAI.Api. This client only forwards
/// the caller's credentials, which it takes from the incoming MCP request, in this order:
///   1. <c>X-Api-Key: &lt;key&gt;</c>
///   2. <c>Authorization: Bearer &lt;key&gt;</c> (the form most MCP clients / connectors can send)
///   3. <c>SiloApi:DefaultApiKey</c> from configuration (optional fallback)
/// and, optionally, <c>X-Related-Account-Id</c> (same header the API documents).
/// Failures are turned into <see cref="McpException"/>s so the LLM gets a readable message.
/// </summary>
public sealed class SiloKnowledgeClient(
    HttpClient http,
    IHttpContextAccessor httpContextAccessor,
    IOptions<SiloApiOptions> options)
{
    private const string ApiKeyHeader = "X-Api-Key";
    // The API sends and expects enums (docType) as numbers; reading also tolerates names.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private static readonly JsonSerializerOptions JsonWrite = new(JsonSerializerDefaults.Web);

    private readonly SiloApiOptions _options = options.Value;

    public async Task<IReadOnlyList<RagSearchHitDto>> SearchAsync(
        RagSearchRequest request, CancellationToken cancellationToken)
    {
        using var message = CreateMessage(HttpMethod.Post, "api/rag/documents/search");
        message.Content = JsonContent.Create(request, options: JsonWrite);

        using var response = await SendAsync(message, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<RagSearchHitDto>>(Json, cancellationToken) ?? [];
    }

    public async Task<RagDocumentDetailsDto?> GetDocumentAsync(Guid documentId, CancellationToken cancellationToken)
    {
        using var message = CreateMessage(HttpMethod.Get, $"api/rag/documents/{documentId}");

        using var response = await SendAsync(message, cancellationToken, allowNotFound: true);
        return response.StatusCode == HttpStatusCode.NotFound
            ? null
            : await response.Content.ReadFromJsonAsync<RagDocumentDetailsDto>(Json, cancellationToken);
    }

    private HttpRequestMessage CreateMessage(HttpMethod method, string relativeUrl)
    {
        var (apiKey, relatedAccountId) = ResolveCredentials();

        if (string.IsNullOrWhiteSpace(apiKey))
            throw new McpException(
                "No SiloAI API key was provided. Configure this MCP connection to send the key as the " +
                "'X-Api-Key' header or as 'Authorization: Bearer <key>'.");

        var message = new HttpRequestMessage(method, relativeUrl);
        message.Headers.Add(ApiKeyHeader, apiKey);

        if (!string.IsNullOrWhiteSpace(relatedAccountId))
            message.Headers.Add(RelatedAccountHeaders.RelatedAccountId, relatedAccountId);

        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return message;
    }

    private (string? ApiKey, string? RelatedAccountId) ResolveCredentials()
    {
        var headers = httpContextAccessor.HttpContext?.Request.Headers;

        string? apiKey = null;
        string? relatedAccountId = null;

        if (headers is not null)
        {
            apiKey = headers[ApiKeyHeader].FirstOrDefault();

            if (string.IsNullOrWhiteSpace(apiKey)
                && AuthenticationHeaderValue.TryParse(headers.Authorization.FirstOrDefault(), out var authorization)
                && string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase))
            {
                apiKey = authorization.Parameter;
            }

            relatedAccountId = headers[RelatedAccountHeaders.RelatedAccountId].FirstOrDefault();
        }

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            apiKey = _options.DefaultApiKey;
            // The default related account only goes with the default key, never with a caller's own key.
            relatedAccountId = string.IsNullOrWhiteSpace(relatedAccountId)
                ? _options.DefaultRelatedAccountId
                : relatedAccountId;
        }

        return (apiKey?.Trim(), relatedAccountId?.Trim());
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage message, CancellationToken cancellationToken, bool allowNotFound = false)
    {
        HttpResponseMessage response;

        try
        {
            response = await http.SendAsync(message, cancellationToken);
        }
        catch (HttpRequestException)
        {
            throw new McpException("The SiloAI knowledge base is unreachable right now. Try again later.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new McpException("The SiloAI knowledge base did not answer in time. Try again later.");
        }

        if (response.IsSuccessStatusCode || (allowNotFound && response.StatusCode == HttpStatusCode.NotFound))
            return response;

        var detail = await ReadErrorAsync(response, cancellationToken);
        var status = response.StatusCode;
        response.Dispose();

        throw new McpException(status switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                => "The SiloAI API key was rejected (missing, invalid, revoked or expired).",
            HttpStatusCode.PaymentRequired
                => "The customer's SiloAI credit is exhausted.",
            HttpStatusCode.BadRequest
                => $"The knowledge base rejected the request: {detail ?? "invalid input"}",
            HttpStatusCode.NotFound
                => "Not found in the knowledge base.",
            _ => $"The knowledge base failed with HTTP {(int)status}."
        });
    }

    /// <summary>The API answers errors as <c>{ "message": ... }</c> or <c>{ "error": ... }</c>.</summary>
    private static async Task<string?> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            foreach (var name in new[] { "message", "error" })
                if (document.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
                    return value.GetString();
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            // Not a JSON error body: fall back to the status code message.
        }

        return null;
    }
}
