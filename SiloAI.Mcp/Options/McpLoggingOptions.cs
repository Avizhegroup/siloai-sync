namespace SiloAI.Mcp.Options;

/// <summary>
/// How much of each received MCP request is written to the log (section <c>McpLogging</c>). API keys, OAuth
/// tokens, authorization codes and header values are never logged whatever these settings say; a request
/// is tied to its caller by a short one-way key fingerprint instead.
/// </summary>
public sealed class McpLoggingOptions
{
    public const string SectionName = "McpLogging";

    /// <summary>
    /// Log the arguments of <c>tools/call</c> requests (for example the search query), truncated to
    /// <see cref="MaxValueLength"/>. When false only the argument names are logged.
    /// </summary>
    public bool LogToolArguments { get; set; } = true;

    /// <summary>Longest argument value written to the log, in characters.</summary>
    public int MaxValueLength { get; set; } = 200;

    /// <summary>
    /// Optional rolling log file, e.g. <c>logs/silo-mcp-.log</c> (a date is added before the extension, 14 files
    /// are kept). Empty = no file. The application-pool identity needs write access to the folder.
    /// </summary>
    public string? FilePath { get; set; }
}
