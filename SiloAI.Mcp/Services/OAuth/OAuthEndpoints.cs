using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using SiloAI.Mcp.Options;
using SiloAI.Mcp.Services.Logging;

namespace SiloAI.Mcp.Services.OAuth;

/// <summary>
/// A small OAuth 2.1 authorization server (authorization-code + PKCE S256, dynamic client registration,
/// refresh tokens) so that connector UIs which cannot send headers — Claude, ChatGPT — can sign a user in.
/// "Signing in" means pasting a SiloAI API key on our page; the key is validated against SiloAI.Api and
/// then lives only inside encrypted tokens (see <see cref="OAuthTokenService"/>). Revoking the key in
/// SiloAI cuts the connector's access immediately.
/// </summary>
public static class OAuthEndpoints
{
    public static IEndpointRouteBuilder MapMcpOAuth(this IEndpointRouteBuilder app)
    {
        app.MapGet("/.well-known/oauth-protected-resource", ProtectedResource);
        app.MapGet("/.well-known/oauth-protected-resource/{**resourcePath}", ProtectedResource);
        app.MapGet("/.well-known/oauth-authorization-server", AuthorizationServer);
        app.MapGet("/.well-known/openid-configuration", AuthorizationServer);

        app.MapPost("/oauth/register", Register);
        app.MapGet("/oauth/authorize", AuthorizeGet);
        app.MapPost("/oauth/authorize", AuthorizePost);
        app.MapPost("/oauth/token", Token);

        return app;
    }

    // ---------------------------------------------------------------- discovery

    private static IResult ProtectedResource(HttpContext ctx, McpPublicUrls urls, IOptions<McpOAuthOptions> options)
    {
        var baseUrl = urls.BaseUrl(ctx.Request);
        var resourcePath = ctx.Request.RouteValues["resourcePath"] as string;

        var resource = string.IsNullOrWhiteSpace(resourcePath)
            ? baseUrl + "/"
            : $"{baseUrl}/{resourcePath.Trim('/')}";

        return Json(new Dictionary<string, object?>
        {
            ["resource"] = resource,
            ["authorization_servers"] = new[] { baseUrl },
            ["scopes_supported"] = new[] { options.Value.Scope },
            ["bearer_methods_supported"] = new[] { "header" },
            ["resource_name"] = "SiloAI Knowledge Base"
        });
    }

    private static IResult AuthorizationServer(HttpContext ctx, McpPublicUrls urls, IOptions<McpOAuthOptions> options)
    {
        var baseUrl = urls.BaseUrl(ctx.Request);

        return Json(new Dictionary<string, object?>
        {
            ["issuer"] = baseUrl,
            ["authorization_endpoint"] = baseUrl + "/oauth/authorize",
            ["token_endpoint"] = baseUrl + "/oauth/token",
            ["registration_endpoint"] = baseUrl + "/oauth/register",
            ["response_types_supported"] = new[] { "code" },
            ["grant_types_supported"] = new[] { "authorization_code", "refresh_token" },
            ["code_challenge_methods_supported"] = new[] { "S256" },
            ["token_endpoint_auth_methods_supported"] = new[] { "none" },
            ["scopes_supported"] = new[] { options.Value.Scope },
            ["authorization_response_iss_parameter_supported"] = true
        });
    }

    // ---------------------------------------------------------------- dynamic client registration

    private static async Task<IResult> Register(HttpContext ctx, OAuthTokenService tokens, ILoggerFactory loggerFactory)
    {
        var log = loggerFactory.CreateLogger("SiloAI.Mcp.OAuth");

        JsonElement body;

        try
        {
            body = await ctx.Request.ReadFromJsonAsync<JsonElement>(ctx.RequestAborted);
        }
        catch (JsonException)
        {
            log.LogWarning("OAuth client registration rejected: body is not JSON");
            return OAuthError("invalid_client_metadata", "The body must be a JSON object.");
        }

        if (body.ValueKind != JsonValueKind.Object
            || !body.TryGetProperty("redirect_uris", out var uris)
            || uris.ValueKind != JsonValueKind.Array)
        {
            log.LogWarning("OAuth client registration rejected: redirect_uris missing");
            return OAuthError("invalid_redirect_uri", "redirect_uris is required.");
        }

        var redirectUris = new List<string>();

        foreach (var item in uris.EnumerateArray())
        {
            var value = item.ValueKind == JsonValueKind.String ? item.GetString() : null;

            if (value is null || value.Length > 2048
                || !Uri.TryCreate(value, UriKind.Absolute, out var parsed)
                || !tokens.IsRedirectAllowed(parsed))
            {
                log.LogWarning("OAuth client registration rejected: redirect URI not allowed ({RedirectUri})",
                    McpLogging.Truncate(value, 200));
                return OAuthError("invalid_redirect_uri", $"Redirect URI not allowed: {value}");
            }

            redirectUris.Add(value);
        }

        if (redirectUris.Count is 0 or > 10)
            return OAuthError("invalid_redirect_uri", "Between 1 and 10 redirect URIs are required.");

        var name = body.TryGetProperty("client_name", out var nameElement) && nameElement.ValueKind == JsonValueKind.String
            ? Truncate(nameElement.GetString(), 100)
            : "MCP client";

        log.LogInformation("OAuth client registered: {ClientName}, redirect {RedirectUris}", name, redirectUris);

        var clientId = OAuthTokenService.ClientIdPrefix + tokens.Protect(
            OAuthTokenService.ClientPurpose,
            new ClientRegistration(name, [.. redirectUris]),
            TimeSpan.FromDays(5 * 365));

        return Json(new Dictionary<string, object?>
        {
            ["client_id"] = clientId,
            ["client_name"] = name,
            ["redirect_uris"] = redirectUris,
            ["grant_types"] = new[] { "authorization_code", "refresh_token" },
            ["response_types"] = new[] { "code" },
            ["token_endpoint_auth_method"] = "none"
        }, StatusCodes.Status201Created);
    }

    // ---------------------------------------------------------------- authorize (sign-in page)

    private static IResult AuthorizeGet(
        HttpContext ctx, OAuthTokenService tokens, McpPublicUrls urls, IOptions<McpOAuthOptions> options,
        ILoggerFactory loggerFactory)
    {
        var log = loggerFactory.CreateLogger("SiloAI.Mcp.OAuth");
        var query = ctx.Request.Query;
        string Q(string key) => query[key].ToString();

        if (!tokens.TryReadClient(Q("client_id"), out var client))
        {
            log.LogWarning("OAuth authorize rejected: unknown client_id");
            return ErrorPage("This connection request is not valid (unknown client). Start it again from your AI app.");
        }

        var redirectUri = Q("redirect_uri");

        if (string.IsNullOrEmpty(redirectUri) && client.RedirectUris.Length == 1)
            redirectUri = client.RedirectUris[0];

        if (!client.RedirectUris.Contains(redirectUri, StringComparer.Ordinal))
        {
            log.LogWarning("OAuth authorize rejected for {ClientName}: redirect_uri does not match the registration ({RedirectUri})",
                client.Name, McpLogging.Truncate(redirectUri, 200));
            return ErrorPage("This connection request is not valid (redirect address does not match). Start it again from your AI app.");
        }

        var state = Q("state");
        var baseUrl = urls.BaseUrl(ctx.Request);

        if (Q("response_type") != "code")
            return RedirectWithError(redirectUri, baseUrl, state, "unsupported_response_type", "Only response_type=code is supported.");

        var challenge = Q("code_challenge");

        if (string.IsNullOrEmpty(challenge) || Q("code_challenge_method") != "S256")
            return RedirectWithError(redirectUri, baseUrl, state, "invalid_request", "PKCE with code_challenge_method=S256 is required.");

        var resource = Q("resource");

        if (!string.IsNullOrEmpty(resource) && !urls.IsValidResource(ctx.Request, resource))
            return RedirectWithError(redirectUri, baseUrl, state, "invalid_target", "Unknown resource.");

        var request = new AuthRequest(
            Q("client_id"), redirectUri, challenge,
            string.IsNullOrEmpty(state) ? null : state,
            string.IsNullOrEmpty(resource) ? null : resource,
            options.Value.Scope);

        var blob = tokens.Protect(OAuthTokenService.AuthRequestPurpose, request, TimeSpan.FromMinutes(15));

        log.LogInformation("OAuth sign-in page shown for {ClientName} (redirect {RedirectUri})",
            client.Name, McpLogging.Truncate(redirectUri, 200));

        return LoginPage(blob, client.Name, redirectUri, null);
    }

    private static async Task<IResult> AuthorizePost(
        HttpContext ctx, OAuthTokenService tokens, McpPublicUrls urls, SiloKnowledgeClient silo,
        ILoggerFactory loggerFactory)
    {
        var log = loggerFactory.CreateLogger("SiloAI.Mcp.OAuth");

        if (!ctx.Request.HasFormContentType)
            return ErrorPage("Invalid request.");

        var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
        var blob = form["request"].ToString();

        if (!tokens.TryUnprotect<AuthRequest>(OAuthTokenService.AuthRequestPurpose, blob, out var request)
            || !tokens.TryReadClient(request.ClientId, out var client))
        {
            log.LogWarning("OAuth sign-in submitted with an expired or invalid request");
            return ErrorPage("This sign-in page expired. Start the connection again from your AI app.");
        }

        var apiKey = form["api_key"].ToString().Trim();
        var relatedAccountId = form["related_account_id"].ToString().Trim();

        if (apiKey.Length == 0)
            return LoginPage(blob, client.Name, request.RedirectUri, "Enter your SiloAI API key.");

        var check = await silo.ValidateApiKeyAsync(
            apiKey, relatedAccountId.Length == 0 ? null : relatedAccountId, ctx.RequestAborted);

        var fingerprint = McpLogging.Fingerprint(apiKey);

        if (check == ApiKeyCheck.Rejected)
        {
            log.LogWarning("OAuth sign-in for {ClientName} rejected: SiloAI did not accept key {KeyFingerprint}",
                client.Name, fingerprint);
            return LoginPage(blob, client.Name, request.RedirectUri, "SiloAI did not accept that API key (or related account id).");
        }

        if (check == ApiKeyCheck.Unreachable)
        {
            log.LogWarning("OAuth sign-in for {ClientName} failed: SiloAI API unreachable while checking key {KeyFingerprint}",
                client.Name, fingerprint);
            return LoginPage(blob, client.Name, request.RedirectUri, "SiloAI could not be reached to check the key. Try again in a moment.");
        }

        log.LogInformation("OAuth sign-in for {ClientName} succeeded with key {KeyFingerprint}", client.Name, fingerprint);

        var code = tokens.Protect(
            OAuthTokenService.CodePurpose,
            new AuthCode(
                apiKey, relatedAccountId.Length == 0 ? null : relatedAccountId, request.ClientId,
                request.RedirectUri, request.CodeChallenge, request.Resource, request.Scope,
                Guid.NewGuid().ToString("N")),
            TimeSpan.FromMinutes(5));

        var parameters = new Dictionary<string, string?>
        {
            ["code"] = code,
            ["iss"] = urls.BaseUrl(ctx.Request)
        };

        if (request.State is not null)
            parameters["state"] = request.State;

        return Results.Redirect(QueryHelpers.AddQueryString(request.RedirectUri, parameters));
    }

    // ---------------------------------------------------------------- token

    private static async Task<IResult> Token(
        HttpContext ctx, OAuthTokenService tokens, McpPublicUrls urls, IOptions<McpOAuthOptions> options,
        ILoggerFactory loggerFactory)
    {
        var log = loggerFactory.CreateLogger("SiloAI.Mcp.OAuth");

        ctx.Response.Headers.CacheControl = "no-store";
        ctx.Response.Headers.Pragma = "no-cache";

        if (!ctx.Request.HasFormContentType)
            return OAuthError("invalid_request", "The token request must be application/x-www-form-urlencoded.");

        var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
        var clientId = form["client_id"].ToString();

        if (!tokens.TryReadClient(clientId, out var client))
        {
            log.LogWarning("OAuth token request rejected: unknown client");
            return OAuthError("invalid_client", "Unknown client.", StatusCodes.Status401Unauthorized);
        }

        var resource = form["resource"].ToString();

        if (!string.IsNullOrEmpty(resource) && !urls.IsValidResource(ctx.Request, resource))
            return OAuthError("invalid_target", "Unknown resource.");

        AccessGrant grant;

        switch (form["grant_type"].ToString())
        {
            case "authorization_code":
            {
                if (!tokens.TryUnprotect<AuthCode>(OAuthTokenService.CodePurpose, form["code"].ToString(), out var code)
                    || code.ClientId != clientId
                    || code.RedirectUri != form["redirect_uri"].ToString()
                    || !OAuthTokenService.VerifyPkce(form["code_verifier"].ToString(), code.CodeChallenge)
                    || !tokens.TryConsumeCode(code.Jti))
                {
                    log.LogWarning("OAuth token request for {ClientName} rejected: authorization code invalid, expired, reused or PKCE failed", client.Name);
                    return OAuthError("invalid_grant", "The authorization code is invalid, expired or already used.");
                }

                grant = new AccessGrant(code.ApiKey, code.RelatedAccountId, clientId, code.Scope);
                break;
            }

            case "refresh_token":
            {
                if (!tokens.TryReadRefreshToken(form["refresh_token"].ToString(), out var refreshed)
                    || refreshed.ClientId != clientId)
                {
                    log.LogInformation("OAuth refresh for {ClientName} rejected: refresh token invalid or expired", client.Name);
                    return OAuthError("invalid_grant", "The refresh token is invalid or expired.");
                }

                grant = refreshed;
                break;
            }

            default:
                return OAuthError("unsupported_grant_type", "Use authorization_code or refresh_token.");
        }

        log.LogInformation("OAuth tokens issued ({GrantType}) to {ClientName} for key {KeyFingerprint}",
            form["grant_type"].ToString(), client.Name, McpLogging.Fingerprint(grant.ApiKey));

        return Json(new Dictionary<string, object?>
        {
            ["access_token"] = tokens.CreateAccessToken(grant),
            ["token_type"] = "Bearer",
            ["expires_in"] = options.Value.AccessTokenMinutes * 60,
            ["refresh_token"] = tokens.CreateRefreshToken(grant),
            ["scope"] = grant.Scope
        });
    }

    // ---------------------------------------------------------------- helpers

    private static IResult Json(object body, int statusCode = StatusCodes.Status200OK)
        => Results.Text(JsonSerializer.Serialize(body), "application/json", Encoding.UTF8, statusCode);

    private static IResult OAuthError(string error, string description, int statusCode = StatusCodes.Status400BadRequest)
        => Json(new Dictionary<string, object?> { ["error"] = error, ["error_description"] = description }, statusCode);

    private static IResult RedirectWithError(string redirectUri, string issuer, string state, string error, string description)
    {
        var parameters = new Dictionary<string, string?>
        {
            ["error"] = error,
            ["error_description"] = description,
            ["iss"] = issuer
        };

        if (!string.IsNullOrEmpty(state))
            parameters["state"] = state;

        return Results.Redirect(QueryHelpers.AddQueryString(redirectUri, parameters));
    }

    private static string? Truncate(string? value, int max)
        => string.IsNullOrWhiteSpace(value) ? "MCP client" : value.Length <= max ? value : value[..max];

    private static IResult ErrorPage(string message)
        => Page($"<h1>Connection problem</h1><p class=\"error\">{WebUtility.HtmlEncode(message)}</p>", StatusCodes.Status400BadRequest);

    private static IResult LoginPage(string requestBlob, string clientName, string redirectUri, string? error)
    {
        var host = Uri.TryCreate(redirectUri, UriKind.Absolute, out var uri)
            ? (uri.IsDefaultPort || uri.Scheme is not ("http" or "https") ? uri.Host : $"{uri.Host}:{uri.Port}")
            : redirectUri;

        if (string.IsNullOrEmpty(host) && uri is not null)
            host = uri.Scheme + "://";

        var html = new StringBuilder();
        html.Append("<h1>Connect to SiloAI</h1>");
        html.Append($"<p><strong>{WebUtility.HtmlEncode(clientName)}</strong> asks to search your SiloAI knowledge base. ");
        html.Append($"After you continue you will be sent back to <strong>{WebUtility.HtmlEncode(host)}</strong>. ");
        html.Append("Continue only if you started this connection yourself.</p>");

        if (error is not null)
            html.Append($"<p class=\"error\">{WebUtility.HtmlEncode(error)}</p>");

        html.Append("<form method=\"post\" action=\"/oauth/authorize\">");
        html.Append($"<input type=\"hidden\" name=\"request\" value=\"{WebUtility.HtmlEncode(requestBlob)}\">");
        html.Append("<label for=\"api_key\">SiloAI API key</label>");
        html.Append("<input id=\"api_key\" name=\"api_key\" type=\"password\" autocomplete=\"off\" required autofocus>");
        html.Append("<label for=\"related_account_id\">Related account id <span class=\"hint\">(optional)</span></label>");
        html.Append("<input id=\"related_account_id\" name=\"related_account_id\" type=\"text\" autocomplete=\"off\">");
        html.Append("<button type=\"submit\">Allow access</button>");
        html.Append("</form>");
        html.Append("<p class=\"hint\">The connector can search and read documents available to this key. ");
        html.Append("Revoke the key in SiloAI at any time to remove its access.</p>");

        return Page(html.ToString(), StatusCodes.Status200OK);
    }

    private static IResult Page(string body, int statusCode)
    {
        const string template = """
            <!doctype html>
            <html lang="en"><head><meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>SiloAI knowledge base</title>
            <style>
              body{font-family:system-ui,Segoe UI,Arial,sans-serif;background:#f4f5f7;margin:0;padding:24px;color:#1b1f24}
              main{max-width:440px;margin:6vh auto;background:#fff;padding:28px;border-radius:12px;box-shadow:0 2px 12px rgba(0,0,0,.08)}
              h1{font-size:1.3rem;margin:0 0 12px}
              label{display:block;margin:16px 0 6px;font-weight:600}
              input[type=password],input[type=text]{width:100%;box-sizing:border-box;padding:10px;border:1px solid #c5cad1;border-radius:8px;font-size:1rem}
              button{margin-top:20px;width:100%;padding:12px;border:0;border-radius:8px;background:#1f6feb;color:#fff;font-size:1rem;cursor:pointer}
              .error{color:#b42318}.hint{color:#59636e;font-size:.9rem;font-weight:400}
              @media (prefers-color-scheme:dark){body{background:#0d1117;color:#e6edf3}main{background:#161b22}input[type=password],input[type=text]{background:#0d1117;color:#e6edf3;border-color:#30363d}.hint{color:#9aa4af}.error{color:#ff7b72}}
            </style></head><body><main>{{BODY}}</main></body></html>
            """;

        return new HtmlResult(template.Replace("{{BODY}}", body), statusCode);
    }

    /// <summary>HTML response that cannot be framed (clickjacking) and is never cached.</summary>
    private sealed class HtmlResult(string html, int statusCode) : IResult
    {
        public async Task ExecuteAsync(HttpContext httpContext)
        {
            var response = httpContext.Response;
            response.StatusCode = statusCode;
            response.ContentType = "text/html; charset=utf-8";
            response.Headers.CacheControl = "no-store";
            response.Headers["X-Frame-Options"] = "DENY";
            response.Headers["Content-Security-Policy"] = "frame-ancestors 'none'";
            response.Headers["Referrer-Policy"] = "no-referrer";
            await response.WriteAsync(html, Encoding.UTF8);
        }
    }
}
