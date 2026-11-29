namespace SiloAI.Domains;

/// <summary>
/// A tenant of a customer. A platform customer (for example SiloAI.Platform) maps each of its own
/// users to one workspace; every document, chunk, instruction override, chat session and usage row
/// belongs to exactly one workspace, so tenants can never see each other's data. Credit is NOT per
/// workspace: it stays on the customer's ledger account and the workspace only groups usage.
///
/// One built-in "global" workspace (<see cref="WorkspaceDefaults.GlobalId"/>, no customer) holds
/// all data that existed before workspaces were introduced and is what admin users and keys
/// without workspace scope keep working on — so nothing that works today changes.
/// </summary>
[Table("tbl_Workspaces")]
public class Workspace
{
    [Column("fld_Id")]
    public Guid Id { get; set; }

    /// <summary>Owning customer; null only for the built-in global workspace.</summary>
    [Column("fld_CustomerId")]
    public int? CustomerId { get; set; }

    public Customer? Customer { get; set; }

    /// <summary>The platform's own id for this tenant (for example its user id). Unique per customer.</summary>
    [Required]
    [Column("fld_ExternalId")]
    [StringLength(WorkspaceDefaults.ExternalIdMaxLength)]
    public string ExternalId { get; set; } = string.Empty;

    [Required]
    [Column("fld_Name")]
    [StringLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [Column("fld_Status")]
    [StringLength(20)]
    public string Status { get; set; } = WorkspaceStatus.Active;

    /// <summary>Maximum number of documents; null = the customer default (null there = unlimited).</summary>
    [Column("fld_MaxDocuments")]
    public int? MaxDocuments { get; set; }

    /// <summary>Maximum total size of stored documents in megabytes; null = the customer default.</summary>
    [Column("fld_MaxStorageMb")]
    public int? MaxStorageMb { get; set; }

    /// <summary>Maximum billed requests per calendar day; null = the customer default.</summary>
    [Column("fld_MaxRequestsPerDay")]
    public int? MaxRequestsPerDay { get; set; }

    [Column("fld_CreatedAt")]
    public DateTime CreatedAt { get; set; }

    [Column("fld_UpdatedAt")]
    public DateTime UpdatedAt { get; set; }

    [Column("fld_DeletedAt")]
    public DateTime? DeletedAt { get; set; }
}

public static class WorkspaceStatus
{
    public const string Active = "Active";
    public const string Suspended = "Suspended";
    public const string Deleting = "Deleting";
    public const string Deleted = "Deleted";
}

public static class WorkspaceDefaults
{
    public const int ExternalIdMaxLength = 200;

    /// <summary>Fixed id of the built-in global workspace (never changes; the migration seeds it).</summary>
    public static readonly Guid GlobalId = new("00000000-0000-0000-0000-000000000001");

    public const string GlobalExternalId = "global";

    /// <summary>
    /// Instruction rows use null for "global"; only a real tenant has its own override rows.
    /// </summary>
    public static Guid? InstructionScope(Guid workspaceId) => workspaceId == GlobalId ? null : workspaceId;
}
