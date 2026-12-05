namespace SiloAI.Application.Shared.Features;

public class RagInstructionDto
{
    public Guid Id { get; set; }

    /// <summary>The customer the instruction belongs to; null = a legacy shared instruction (no customer).</summary>
    public int? CustomerId { get; set; }

    /// <summary>Name of <see cref="CustomerId"/>, filled by the list/get endpoints (null for a legacy shared instruction).</summary>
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
