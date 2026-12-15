namespace SiloAI.Application.Shared.Features;

public class CreateRagInstructionCommand : IRequest<RagInstructionDto>
{
    /// <summary>
    /// The workspace of the instruction (admin; required). A customer's key always writes to its own
    /// workspace and its own customer, so it sends nothing here.
    /// </summary>
    public int? WorkspaceId { get; set; }

    /// <summary>
    /// Limit the instruction to this customer (admin; must belong to the workspace). Null = it applies
    /// to every customer of the workspace.
    /// </summary>
    public int? CustomerId { get; set; }

    public RagDocType? DocType { get; set; }
    public string? Key { get; set; }
    public string? Category { get; set; }
    public string? Tags { get; set; }
    public string Content { get; set; }
    public bool IsSystematic { get; set; }
    public string? CreatorUserId { get; set; }
}
