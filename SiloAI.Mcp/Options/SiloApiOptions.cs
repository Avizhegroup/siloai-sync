using System.ComponentModel.DataAnnotations;

namespace SiloAI.Mcp.Options;

/// <summary>
/// Where the MCP server finds the SiloAI API it forwards knowledge-base requests to (section
/// <c>SiloApi</c> of the configuration).
/// </summary>
public sealed class SiloApiOptions
{
    public const string SectionName = "SiloApi";

    /// <summary>Base address of SiloAI.Api, e.g. <c>https://silo.example.com/</c>.</summary>
    [Required, Url]
    public string BaseUrl { get; set; } = "http://localhost:5300/";

    /// <summary>
    /// Optional fallback API key used when an MCP client sends no key of its own. Leave empty for a
    /// multi-customer server: with a value set, EVERY caller of this MCP server reads that key's
    /// customer data. Meant for a private, single-customer deployment (or for clients that cannot send
    /// headers). Keep it in user-secrets / environment variables, never in appsettings.json.
    /// </summary>
    public string? DefaultApiKey { get; set; }

    /// <summary>Optional fallback <c>X-Related-Account-Id</c> used together with <see cref="DefaultApiKey"/>.</summary>
    public string? DefaultRelatedAccountId { get; set; }

    /// <summary>Timeout of one call to the API, in seconds.</summary>
    [Range(1, 300)]
    public int TimeoutSeconds { get; set; } = 30;
}
