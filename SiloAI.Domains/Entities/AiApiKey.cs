namespace SiloAI.Domains;

[Table("tbl_AiApiKeys")]
public class AiApiKey
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    [Column("fld_Id")]
    public int Id { get; set; }

    [Required]
    [Column("fld_KeyValue")]
    [StringLength(256)]
    public string KeyValue { get; set; }

    [Required]
    [Column("fld_Label")]
    [StringLength(200)]
    public string Label { get; set; }

    [Required]
    [Column("fld_ExpiresAt")]
    public DateTime ExpiresAt { get; set; }

    [Required]
    [Column("fld_IsRevoked")]
    public bool IsRevoked { get; set; }

    [Required]
    [Column("fld_CreatedAt")]
    public DateTime CreatedAt { get; set; }

    [Column("fld_CustomerId")]
    public int? CustomerId { get; set; }

    public Customer? Customer { get; set; }

    /// <summary>Runtime (default) or Management. Existing keys are Runtime.</summary>
    [Column("fld_Kind")]
    public ApiKeyKind Kind { get; set; } = ApiKeyKind.Runtime;

    /// <summary>Legacy (default; global workspace as before), CustomerWide or WorkspaceBound.</summary>
    [Column("fld_Scope")]
    public ApiKeyScope Scope { get; set; } = ApiKeyScope.Legacy;

    /// <summary>Set for <see cref="ApiKeyScope.WorkspaceBound"/> keys.</summary>
    [Column("fld_WorkspaceId")]
    public Guid? WorkspaceId { get; set; }

    public Workspace? Workspace { get; set; }

    /// <summary>For CustomerWide keys: create the workspace on first use instead of rejecting an unknown id.</summary>
    [Column("fld_AutoCreateWorkspaces")]
    public bool AutoCreateWorkspaces { get; set; }

    /// <summary>Maximum calls per minute for this key; null = unlimited.</summary>
    [Column("fld_RateLimitPerMinute")]
    public int? RateLimitPerMinute { get; set; }
}
