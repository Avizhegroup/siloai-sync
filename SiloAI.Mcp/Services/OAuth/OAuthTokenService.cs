using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using SiloAI.Mcp.Options;

namespace SiloAI.Mcp.Services.OAuth;

/// <summary>
/// Creates and reads the encrypted tokens of the built-in OAuth server, checks PKCE, enforces the
/// single use of authorization codes and the redirect-URI allow-list.
/// </summary>
public sealed class OAuthTokenService(
    IDataProtectionProvider dataProtection,
    IMemoryCache cache,
    TimeProvider time,
    IOptions<McpOAuthOptions> options)
{
    public const string ClientIdPrefix = "sc_";
    public const string AccessTokenPrefix = "sat_";
    public const string RefreshTokenPrefix = "srt_";

    public const string ClientPurpose = "client";
    public const string AuthRequestPurpose = "authreq";
    public const string CodePurpose = "code";
    public const string AccessPurpose = "access";
    public const string RefreshPurpose = "refresh";

    private static readonly string[] BlockedSchemes = ["javascript", "data", "file", "vbscript", "about", "blob"];

    private readonly McpOAuthOptions _options = options.Value;
    private readonly object _codeGate = new();

    internal sealed record Envelope<T>(T Payload, long Exp);

    public string Protect<T>(string purpose, T payload, TimeSpan lifetime)
    {
        var envelope = new Envelope<T>(payload, time.GetUtcNow().Add(lifetime).ToUnixTimeSeconds());
        var json = JsonSerializer.SerializeToUtf8Bytes(envelope);
        return WebEncoders.Base64UrlEncode(CreateProtector(purpose).Protect(json));
    }

    public bool TryUnprotect<T>(string purpose, string? token, out T payload)
    {
        payload = default!;

        if (string.IsNullOrWhiteSpace(token))
            return false;

        try
        {
            var bytes = CreateProtector(purpose).Unprotect(WebEncoders.Base64UrlDecode(token));
            var envelope = JsonSerializer.Deserialize<Envelope<T>>(bytes);

            if (envelope?.Payload is null || envelope.Exp < time.GetUtcNow().ToUnixTimeSeconds())
                return false;

            payload = envelope.Payload;
            return true;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or JsonException)
        {
            return false;
        }
    }

    public string CreateAccessToken(AccessGrant grant)
        => AccessTokenPrefix + Protect(AccessPurpose, grant, TimeSpan.FromMinutes(_options.AccessTokenMinutes));

    public string CreateRefreshToken(AccessGrant grant)
        => RefreshTokenPrefix + Protect(RefreshPurpose, grant, TimeSpan.FromDays(_options.RefreshTokenDays));

    public bool TryReadAccessToken(string? token, out AccessGrant grant)
    {
        grant = default!;
        return token is not null
               && token.StartsWith(AccessTokenPrefix, StringComparison.Ordinal)
               && TryUnprotect(AccessPurpose, token[AccessTokenPrefix.Length..], out grant);
    }

    public bool TryReadRefreshToken(string? token, out AccessGrant grant)
    {
        grant = default!;
        return token is not null
               && token.StartsWith(RefreshTokenPrefix, StringComparison.Ordinal)
               && TryUnprotect(RefreshPurpose, token[RefreshTokenPrefix.Length..], out grant);
    }

    public bool TryReadClient(string? clientId, out ClientRegistration client)
    {
        client = default!;
        return clientId is not null
               && clientId.StartsWith(ClientIdPrefix, StringComparison.Ordinal)
               && TryUnprotect(ClientPurpose, clientId[ClientIdPrefix.Length..], out client);
    }

    /// <summary>Marks an authorization code as used; returns false when it was already used.</summary>
    public bool TryConsumeCode(string jti)
    {
        lock (_codeGate)
        {
            var key = "silo-mcp-code:" + jti;

            if (cache.TryGetValue(key, out _))
                return false;

            cache.Set(key, true, TimeSpan.FromMinutes(10));
            return true;
        }
    }

    /// <summary>PKCE S256: <c>BASE64URL(SHA256(code_verifier))</c> must equal the stored challenge.</summary>
    public static bool VerifyPkce(string? codeVerifier, string codeChallenge)
    {
        if (string.IsNullOrEmpty(codeVerifier) || codeVerifier.Length is < 43 or > 128)
            return false;

        var computed = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier)));

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(computed), Encoding.ASCII.GetBytes(codeChallenge));
    }

    /// <summary>
    /// A redirect URI may be registered when it is https, loopback http, or a custom scheme, and — when the
    /// allow-lists are configured — its host / scheme is on them.
    /// </summary>
    public bool IsRedirectAllowed(Uri uri)
    {
        if (!uri.IsAbsoluteUri || !string.IsNullOrEmpty(uri.Fragment))
            return false;

        var scheme = uri.Scheme.ToLowerInvariant();

        if (BlockedSchemes.Contains(scheme))
            return false;

        if (scheme == "https" || scheme == "http")
        {
            if (scheme == "http" && !uri.IsLoopback)
                return false;

            return _options.AllowedRedirectHosts.Length == 0
                   || _options.AllowedRedirectHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
        }

        return _options.AllowedRedirectSchemes.Length == 0
               || _options.AllowedRedirectSchemes.Contains(scheme, StringComparer.OrdinalIgnoreCase);
    }

    private IDataProtector CreateProtector(string purpose)
        => dataProtection.CreateProtector("SiloAI.Mcp.OAuth", purpose);
}
