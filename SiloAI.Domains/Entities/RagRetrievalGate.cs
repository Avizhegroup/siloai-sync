namespace SiloAI.Domains;

/// <summary>What the pre-retrieval gate did with one chat turn. Stored as an integer: never renumber.</summary>
public enum RetrievalGateOutcome
{
    /// <summary>The model said the knowledge base may be needed, so it was searched.</summary>
    Searched = 1,

    /// <summary>The message did not need the knowledge base; no search ran.</summary>
    Skipped = 2,

    /// <summary>The decision call failed or was refused; the knowledge base was searched.</summary>
    Failed = 3
}

/// <summary>Gate settings: the row without a workspace is the default, a workspace row replaces it.</summary>
[Table("tbl_RagRetrievalGateSettings")]
public class RagRetrievalGateSetting
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    [Column("fld_Id")]
    public int Id { get; set; }

    [Column("fld_WorkspaceId")]
    public int? WorkspaceId { get; set; }

    public Workspace? Workspace { get; set; }

    [Column("fld_IsEnabled")]
    public bool IsEnabled { get; set; }

    /// <summary>Retrieval is skipped only when the probability of needing it is below this value.</summary>
    [Column("fld_SkipThreshold")]
    public double SkipThreshold { get; set; }

    /// <summary>Optional description of what the knowledge base covers.</summary>
    [Column("fld_KnowledgeScope")]
    [StringLength(1000)]
    public string? KnowledgeScope { get; set; }

    [Column("fld_UpdatedAt")]
    public DateTime UpdatedAt { get; set; }
}

/// <summary>One gate evaluation. Holds no message text.</summary>
[Table("tbl_RagRetrievalGateLogs")]
public class RagRetrievalGateLog
{
    [Column("fld_Id")]
    public Guid Id { get; set; }

    /// <summary>The workspace whose settings applied.</summary>
    [Column("fld_WorkspaceId")]
    public int? WorkspaceId { get; set; }

    public Workspace? Workspace { get; set; }

    /// <summary>The customer who sent the message and was billed.</summary>
    [Column("fld_CustomerId")]
    public int? CustomerId { get; set; }

    public Customer? Customer { get; set; }

    [Column("fld_ConversationId")]
    public Guid? ConversationId { get; set; }

    [Column("fld_Score")]
    public double? Score { get; set; }

    [Column("fld_Threshold")]
    public double Threshold { get; set; }

    [Column("fld_Outcome")]
    public RetrievalGateOutcome Outcome { get; set; }

    [Column("fld_DurationMs")]
    public int DurationMs { get; set; }

    [Column("fld_ChargeToman")]
    public decimal ChargeToman { get; set; }

    [Column("fld_CreatedAt")]
    public DateTime CreatedAt { get; set; }
}
