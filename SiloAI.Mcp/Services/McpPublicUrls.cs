using Microsoft.Extensions.Options;
using SiloAI.Mcp.Options;

namespace SiloAI.Mcp.Services;

/// <summary>Builds the public URLs that appear in the OAuth discovery documents and challenges.</summary>
public sealed class McpPublicUrls(IOptions<McpOAuthOptions> options)
{
    private readonly McpOAuthOptions _options = options.Value;

    /// <summary>Public base URL without a trailing slash.</summary>
    public string BaseUrl(HttpRequest request)
        => !string.IsNullOrWhiteSpace(_options.PublicBaseUrl)
            ? _options.PublicBaseUrl.TrimEnd('/')
            : $"{request.Scheme}://{request.Host}{request.PathBase}";

    /// <summary>RFC 9728 metadata URL matching the endpoint the client called ("/mcp" or the root).</summary>
    public string ProtectedResourceMetadataUrl(HttpRequest request)
    {
        var onMcpPath = request.Path.StartsWithSegments("/mcp", StringComparison.OrdinalIgnoreCase);
        return $"{BaseUrl(request)}/.well-known/oauth-protected-resource{(onMcpPath ? "/mcp" : "")}";
    }

    /// <summary>The resource identifiers a token may be requested for.</summary>
    public bool IsValidResource(HttpRequest request, string resource)
    {
        var normalized = resource.TrimEnd('/');
        var baseUrl = BaseUrl(request);

        return string.Equals(normalized, baseUrl, StringComparison.OrdinalIgnoreCase)
               || string.Equals(normalized, baseUrl + "/mcp", StringComparison.OrdinalIgnoreCase);
    }
}
