namespace SiloAI.Application.Shared.Features;

public class UpdateRagInstructionCommand : IRequest<RagInstructionDto?>
{
    public Guid Id { get; set; }

    /// <summary>
    /// Move the instruction to this customer (admin only). Null keeps the current owner, which is what
    /// API-key callers and older clients send.
    /// </summary>
    public int? CustomerId { get; set; }

    public RagDocType? DocType { get; set; }
    public string? Key { get; set; }
    public string? Category { get; set; }
    public string? Tags { get; set; }
    public string Content { get; set; }
    public bool IsSystematic { get; set; }
    public bool IsActive { get; set; }
    public string? UpdaterUserId { get; set; }
}
