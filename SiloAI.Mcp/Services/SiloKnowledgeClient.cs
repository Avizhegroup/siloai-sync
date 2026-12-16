using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModelContextProtocol;
using SiloAI.Application.Shared.Features;

namespace SiloAI.Mcp.Services;

/// <summary>Result of checking an API key against SiloAI.Api (used by the OAuth sign-in page).</summary>
public enum ApiKeyCheck
{
    Valid,
    Rejected,
    Unreachable
}

/// <summary>
/// Calls the existing SiloAI RAG endpoints (<c>POST api/rag/documents/search</c> and
/// <c>GET api/rag/documents/{id}</c>) on behalf of the MCP caller.
///
/// The MCP server holds no data and no business rules of its own: authentication, workspace /
/// related-account isolation and the vector search all stay in SiloAI.Api. This client only forwards
/// the caller's credentials, which <see cref="McpCredentialResolver"/> reads from the incoming MCP request
/// (X-Api-Key, Bearer API key, OAuth access token, or the configured default key).
/// Failures are turned into <see cref="McpException"/>s so the LLM gets a readable message.
/// </summary>
public sealed class SiloKnowledgeClient(
    HttpClient http,
    IHttpContextAccessor httpContextAccessor,
    McpCredentialResolver credentialResolver,
    ILogger<SiloKnowledgeClient> logger)
{
    private const string ApiKeyHeader = McpCredentialResolver.ApiKeyHeader;
    // The API sends and expects enums (docType) as numbers; reading also tolerates names.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private static readonly JsonSerializerOptions JsonWrite = new(JsonSerializerDefaults.Web);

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

    /// <summary>
    /// Checks a key the way the sign-in page needs it: asking for the nil-GUID document is cheap and
    /// answers 401/403 for a bad key and 404 for a good one.
    /// </summary>
    public async Task<ApiKeyCheck> ValidateApiKeyAsync(
        string apiKey, string? relatedAccountId, CancellationToken cancellationToken)
    {
        using var message = CreateMessage(
            HttpMethod.Get, $"api/rag/documents/{Guid.Empty}", new McpCredentials(apiKey, relatedAccountId));

        try
        {
            using var response = await http.SendAsync(message, cancellationToken);

            return response.StatusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.BadRequest => ApiKeyCheck.Rejected,
                HttpStatusCode.NotFound or HttpStatusCode.PaymentRequired => ApiKeyCheck.Valid,
                _ => response.IsSuccessStatusCode ? ApiKeyCheck.Valid : ApiKeyCheck.Unreachable
            };
        }
        catch (HttpRequestException)
        {
            return ApiKeyCheck.Unreachable;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ApiKeyCheck.Unreachable;
        }
    }

    private HttpRequestMessage CreateMessage(HttpMethod method, string relativeUrl, McpCredentials? credentials = null)
    {
        credentials ??= credentialResolver.Resolve(httpContextAccessor.HttpContext).Credentials;

        if (credentials is null || string.IsNullOrWhiteSpace(credentials.ApiKey))
            throw new McpException(
                "No SiloAI credentials were provided. Sign in to the connector with your SiloAI API key, or send " +
                "the key as the 'X-Api-Key' header or as 'Authorization: Bearer <key>'.");

        var message = new HttpRequestMessage(method, relativeUrl);
        message.Headers.Add(ApiKeyHeader, credentials.ApiKey);

        if (!string.IsNullOrWhiteSpace(credentials.RelatedAccountId))
            message.Headers.Add(RelatedAccountHeaders.RelatedAccountId, credentials.RelatedAccountId);

        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return message;
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage message, CancellationToken cancellationToken, bool allowNotFound = false)
    {
        HttpResponseMessage response;
        var path = message.RequestUri?.AbsolutePath ?? message.RequestUri?.OriginalString;
        var started = System.Diagnostics.Stopwatch.GetTimestamp();

        try
        {
            response = await http.SendAsync(message, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "SiloAI API {HttpMethod} {ApiPath} is unreachable ({ElapsedMs} ms)",
                message.Method.Method, path, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            throw new McpException("The SiloAI knowledge base is unreachable right now. Try again later.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("SiloAI API {HttpMethod} {ApiPath} timed out after {ElapsedMs} ms",
                message.Method.Method, path, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            throw new McpException("The SiloAI knowledge base did not answer in time. Try again later.");
        }

        var elapsedMs = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;

        if (response.IsSuccessStatusCode || (allowNotFound && response.StatusCode == HttpStatusCode.NotFound))
        {
            logger.LogDebug("SiloAI API {HttpMethod} {ApiPath} responded {StatusCode} in {ElapsedMs:0.0} ms",
                message.Method.Method, path, (int)response.StatusCode, elapsedMs);
            return response;
        }

        var detail = await ReadErrorAsync(response, cancellationToken);
        var status = response.StatusCode;
        response.Dispose();

        logger.LogWarning("SiloAI API {HttpMethod} {ApiPath} failed with {StatusCode} in {ElapsedMs:0.0} ms: {ApiError}",
            message.Method.Method, path, (int)status, elapsedMs, detail);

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
