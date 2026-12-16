namespace SiloAI.Mcp.Services;

public static class McpPaths
{
    /// <summary>The MCP transport endpoints ("/mcp", the root, and the legacy SSE paths).</summary>
    public static bool IsMcpPath(PathString path)
        => path == "/"
           || path.StartsWithSegments("/mcp", StringComparison.OrdinalIgnoreCase)
           || path.StartsWithSegments("/sse", StringComparison.OrdinalIgnoreCase)
           || path.StartsWithSegments("/message", StringComparison.OrdinalIgnoreCase);
}
