namespace SiloAI.Mcp.Services;

/// <summary>The SiloAI API key (and optional related account) a request acts as.</summary>
public sealed record McpCredentials(string ApiKey, string? RelatedAccountId);

/// <summary>Outcome of reading credentials from an incoming MCP request.</summary>
/// <param name="Method">
/// How the caller authenticated, for logging: <c>api-key-header</c>, <c>bearer-api-key</c>, <c>oauth-token</c>,
/// <c>default-key</c>, <c>invalid-token</c> or <c>none</c>.
/// </param>
public sealed record McpCredentialResolution(McpCredentials? Credentials, bool InvalidToken, string Method = "none");
