using System.Net.Http.Headers;
using Microsoft.Extensions.Options;
using SiloAI.Application.Shared.Features;
using SiloAI.Mcp.Options;
using SiloAI.Mcp.Services.OAuth;

namespace SiloAI.Mcp.Services;

/// <summary>
/// Works out which SiloAI API key an MCP request acts as, in this order:
///   1. <c>X-Api-Key: &lt;key&gt;</c>
///   2. <c>Authorization: Bearer &lt;token&gt;</c> where the token is either an OAuth access token issued by this
///      server (Claude / ChatGPT connectors) or a raw SiloAI API key (VS Code, Claude Code, scripts)
///   3. <c>SiloApi:DefaultApiKey</c> from configuration (optional, private deployments only)
/// The optional <c>X-Related-Account-Id</c> header applies to 1 and 2 (an OAuth token carries its own).
/// </summary>
public sealed class McpCredentialResolver(OAuthTokenService tokens, IOptions<SiloApiOptions> apiOptions)
{
    public const string ApiKeyHeader = "X-Api-Key";

    private readonly SiloApiOptions _apiOptions = apiOptions.Value;

    public McpCredentialResolution Resolve(HttpContext? context)
    {
        var headers = context?.Request.Headers;
        var headerRelatedAccount = headers?[RelatedAccountHeaders.RelatedAccountId].FirstOrDefault()?.Trim();
        var invalidToken = false;

        if (headers is not null)
        {
            var apiKey = headers[ApiKeyHeader].FirstOrDefault()?.Trim();

            if (!string.IsNullOrWhiteSpace(apiKey))
                return new(new McpCredentials(apiKey, NullIfEmpty(headerRelatedAccount)), false, "api-key-header");

            if (AuthenticationHeaderValue.TryParse(headers.Authorization.FirstOrDefault(), out var authorization)
                && string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(authorization.Parameter))
            {
                var bearer = authorization.Parameter.Trim();

                if (bearer.StartsWith(OAuthTokenService.AccessTokenPrefix, StringComparison.Ordinal))
                {
                    if (tokens.TryReadAccessToken(bearer, out var grant))
                        return new(new McpCredentials(grant.ApiKey, NullIfEmpty(grant.RelatedAccountId) ?? NullIfEmpty(headerRelatedAccount)), false, "oauth-token");

                    // Looks like one of our tokens but is expired / not ours: let the client refresh it.
                    invalidToken = true;
                }
                else
                {
                    return new(new McpCredentials(bearer, NullIfEmpty(headerRelatedAccount)), false, "bearer-api-key");
                }
            }
        }

        if (!invalidToken && !string.IsNullOrWhiteSpace(_apiOptions.DefaultApiKey))
        {
            return new(new McpCredentials(
                _apiOptions.DefaultApiKey.Trim(),
                NullIfEmpty(headerRelatedAccount) ?? NullIfEmpty(_apiOptions.DefaultRelatedAccountId)), false, "default-key");
        }

        return new(null, invalidToken, invalidToken ? "invalid-token" : "none");
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
