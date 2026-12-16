using System.Text.Json;

namespace SiloAI.Mcp.Services;

/// <summary>
/// Protects the MCP endpoints. A request without usable SiloAI credentials gets <c>401</c> with the
/// <c>WWW-Authenticate</c> header that points to the OAuth protected-resource metadata (MCP authorization
/// spec), which is what makes Claude and ChatGPT start their sign-in flow. Requests that already carry an API
/// key (header or bearer), a valid OAuth token, or hit a server with a configured default key pass through
/// exactly as before. The sign-in, discovery and health endpoints are never challenged.
/// </summary>
public sealed class McpAuthenticationMiddleware(
    RequestDelegate next,
    McpCredentialResolver resolver,
    McpPublicUrls urls)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (!McpPaths.IsMcpPath(context.Request.Path) || HttpMethods.IsOptions(context.Request.Method))
        {
            await next(context);
            return;
        }

        var resolution = resolver.Resolve(context);

        if (resolution.Credentials is not null)
        {
            await next(context);
            return;
        }

        var challenge = $"Bearer realm=\"SiloAI\", resource_metadata=\"{urls.ProtectedResourceMetadataUrl(context.Request)}\"";

        if (resolution.InvalidToken)
            challenge += ", error=\"invalid_token\", error_description=\"The access token is expired or invalid\"";

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = challenge;
        context.Response.ContentType = "application/json";

        await context.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            error = resolution.InvalidToken ? "invalid_token" : "unauthorized",
            error_description = "Sign in with your SiloAI API key (OAuth), or send it as X-Api-Key / Authorization: Bearer."
        }));
    }
}
