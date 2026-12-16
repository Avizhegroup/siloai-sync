using System.Security.Cryptography;
using System.Text;

namespace SiloAI.Mcp.Services.Logging;

public static class McpLogging
{
    private static readonly string[] SensitiveNames =
        ["apikey", "api_key", "api-key", "token", "secret", "password", "authorization", "credential"];

    /// <summary>
    /// First 8 hex characters of SHA-256(api key). Lets you follow one caller across log events and spot
    /// a rejected or abused key without the key itself ever reaching the logs.
    /// </summary>
    public static string Fingerprint(string apiKey)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(apiKey)))[..8].ToLowerInvariant();

    public static bool IsSensitiveName(string name)
        => SensitiveNames.Any(s => name.Contains(s, StringComparison.OrdinalIgnoreCase));

    public static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var singleLine = value.ReplaceLineEndings(" ");
        return singleLine.Length <= maxLength ? singleLine : singleLine[..maxLength] + "…";
    }
}
