namespace SiloAI.Application.Shared.Features;

public class RagInstructionDto
{
    public Guid Id { get; set; }

    /// <summary>The workspace the instruction belongs to.</summary>
    public int WorkspaceId { get; set; }

    /// <summary>Name of <see cref="WorkspaceId"/>, filled by the list/get endpoints.</summary>
    public string? WorkspaceName { get; set; }

    /// <summary>The one customer the instruction applies to; null = every customer of the workspace.</summary>
    public int? CustomerId { get; set; }

    /// <summary>Name of <see cref="CustomerId"/>, filled by the list/get endpoints (null = the whole workspace).</summary>
    public string? CustomerName { get; set; }

    public RagDocType DocType { get; set; }
    public string? Key { get; set; }
    public string? Category { get; set; }
    public string? Tags { get; set; }
    public string Content { get; set; }
    public bool IsSystematic { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreateDateTime { get; set; }
    public DateTime? LastUpdateDateTime { get; set; }
}
