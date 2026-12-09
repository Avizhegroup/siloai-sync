namespace SiloAI.Application.Shared.Features;

public class WorkspaceDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>How many customers belong to the workspace (read-only, for the admin list).</summary>
    public int CustomerCount { get; set; }

    /// <summary>How many knowledge documents belong to the workspace (read-only).</summary>
    public int DocumentCount { get; set; }

    /// <summary>How many instructions belong to the workspace (read-only).</summary>
    public int InstructionCount { get; set; }
}
