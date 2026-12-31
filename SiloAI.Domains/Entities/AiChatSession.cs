namespace SiloAI.Domains;

/// <summary>
/// Server-side persisted Microsoft Agent Framework session state for a conversation.
/// The client only ever knows the <see cref="Id"/> (conversationId); the serialized
/// agent session state never leaves the API.
/// </summary>
[Table("tbl_AiChatSessions")]
public class AiChatSession
{
    [Key]
    [Column("fld_Id")]
    public Guid Id { get; set; }

    [Required]
    [Column("fld_OwnerKey")]
    [StringLength(200)]
    public string OwnerKey { get; set; }

    [Column("fld_RelatedAccountId")]
    public Guid? RelatedAccountId { get; set; }

    [Required]
    [Column("fld_ChatType")]
    [StringLength(50)]
    public string ChatType { get; set; }

    [Column("fld_SessionState")]
    public string SessionState { get; set; }

    /// <summary>Number of user turns sent in this session; used in ledger idempotency keys.</summary>
    [Column("fld_TurnIndex")]
    public int TurnIndex { get; set; }

    /// <summary>The last user message and answer, shortened; context for the retrieval gate.</summary>
    [Column("fld_LastExchange")]
    [StringLength(1500)]
    public string? LastExchange { get; set; }

    [Column("fld_CreatedAt")]
    public DateTime CreatedAt { get; set; }

    [Column("fld_UpdatedAt")]
    public DateTime UpdatedAt { get; set; }
}
