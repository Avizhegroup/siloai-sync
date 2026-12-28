namespace SiloAI.Application.Shared.Features;

public class UpdateRagInstructionCommand : IRequest<RagInstructionDto?>
{
    public Guid Id { get; set; }

    /// <summary>Move the instruction to this workspace (admin only). Null keeps the current one.</summary>
    public int? WorkspaceId { get; set; }

    /// <summary>
    /// Limit the instruction to this customer, which must belong to the workspace (admin only). Null
    /// keeps the current customer; see <see cref="WorkspaceWide"/> to remove it.
    /// </summary>
    public int? CustomerId { get; set; }

    /// <summary>True = apply to every customer of the workspace (clears the customer). Admin only.</summary>
    public bool WorkspaceWide { get; set; }

    public RagDocType? DocType { get; set; }
    public string? Key { get; set; }
    public string? Category { get; set; }
    public string? Tags { get; set; }
    public string Content { get; set; }
    public bool IsSystematic { get; set; }
    public bool IsActive { get; set; }
    public string? UpdaterUserId { get; set; }
}
