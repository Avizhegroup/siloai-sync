namespace SiloAI.Mcp.Services.OAuth;

// Everything the OAuth flow needs to remember travels inside encrypted, expiring tokens (ASP.NET Core
// Data Protection), so the server keeps no database and any restart or second instance with the same key
// ring keeps working.

/// <summary>A client that registered itself; its <c>client_id</c> is this record, encrypted.</summary>
public sealed record ClientRegistration(string Name, string[] RedirectUris);

/// <summary>The validated authorize request, carried through the sign-in form.</summary>
public sealed record AuthRequest(
    string ClientId, string RedirectUri, string CodeChallenge, string? State, string? Resource, string Scope);

/// <summary>Short-lived, single-use authorization code.</summary>
public sealed record AuthCode(
    string ApiKey, string? RelatedAccountId, string ClientId, string RedirectUri,
    string CodeChallenge, string? Resource, string Scope, string Jti);

/// <summary>Content of an access or refresh token.</summary>
public sealed record AccessGrant(string ApiKey, string? RelatedAccountId, string ClientId, string Scope);
