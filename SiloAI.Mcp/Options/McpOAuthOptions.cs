namespace SiloAI.Mcp.Options;

/// <summary>
/// Settings of the built-in OAuth 2.1 authorization server that lets Claude, ChatGPT and other
/// connector UIs (which cannot send custom headers) sign in with a SiloAI API key
/// (section <c>OAuth</c> of the configuration).
/// </summary>
public sealed class McpOAuthOptions
{
    public const string SectionName = "OAuth";

    /// <summary>
    /// Public HTTPS address of this MCP server without a trailing slash, e.g. <c>https://mcp-av.pineai.ir</c>.
    /// It is the OAuth issuer and appears in the discovery documents. When empty it is derived from the
    /// incoming request, which is only reliable when the host/scheme headers are forwarded correctly.
    /// </summary>
    public string? PublicBaseUrl { get; set; }

    /// <summary>Lifetime of an access token, in minutes.</summary>
    public int AccessTokenMinutes { get; set; } = 60;

    /// <summary>Lifetime of a refresh token, in days. After that the user signs in again.</summary>
    public int RefreshTokenDays { get; set; } = 30;

    /// <summary>The one scope this server issues.</summary>
    public string Scope { get; set; } = "knowledge:read";

    /// <summary>
    /// Folder where the ASP.NET Core Data Protection keys are stored. Tokens are encrypted with these keys, so
    /// without a persistent folder every restart / app-pool recycle invalidates all sign-ins. Give the
    /// application-pool identity write access to it.
    /// </summary>
    public string? KeysPath { get; set; }

    /// <summary>
    /// Hosts a client may register as redirect URI host (https, or loopback http). Empty = any host. Because
    /// clients register themselves (dynamic client registration), restricting this list is what prevents a
    /// stranger's app from asking your users for their API key.
    /// </summary>
    public string[] AllowedRedirectHosts { get; set; } = [];

    /// <summary>Custom URI schemes a native client may register (for example <c>vscode</c>). Empty = any.</summary>
    public string[] AllowedRedirectSchemes { get; set; } = [];
}
