using System.Security.Cryptography;
using System.Text;

namespace SiloAI.Application.Api.Features;

/// <summary>Creates API key secrets exactly like the admin key creation does (random, shown once, stored as SHA-256).</summary>
public static class ApiKeySecret
{
    public static (string Plain, string Hash) Generate()
    {
        var rawBytes = new byte[32];
        RandomNumberGenerator.Fill(rawBytes);

        var plain = "sai_" + Convert.ToBase64String(rawBytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        return (plain, Hash(plain));
    }

    public static string Hash(string plain)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(plain))).ToLowerInvariant();
}
