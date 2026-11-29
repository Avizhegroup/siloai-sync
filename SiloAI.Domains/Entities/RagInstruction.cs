namespace SiloAI.Domains;

[Table("tbl_RagInstructions")]
public class RagInstruction
{
    [Column("fld_Id")]
    public Guid Id { get; set; }

    [Required]
    [Column("fld_DocType")]
    [StringLength(50)]
    public int DocType { get; set; }

    [Column("fld_Key")]
    [StringLength(200)]
    public string? Key { get; set; }

    [Column("fld_Category")]
    [StringLength(150)]
    public string? Category { get; set; }

    [Column("fld_Tags")]
    [StringLength(1000)]
    public string? Tags { get; set; }

    [Required]
    [Column("fld_Content")]
    public string Content { get; set; }

    [Required]
    [Column("fld_IsSystematic")]
    public bool IsSystematic { get; set; } = false;

    [Column("fld_IsActive")]
    public bool IsActive { get; set; } = true;

    /// <summary>Null = global instruction; a value = this workspace's own override for the DocType.</summary>
    [Column("fld_WorkspaceId")]
    public Guid? WorkspaceId { get; set; }

    [Column("fld_CreateDateTime")]
    public DateTime CreateDateTime { get; set; }

    [Column("fld_CreatorUserId")]
    [StringLength(100)]
    public string? CreatorUserId { get; set; }

    [Column("fld_LastUpdateDateTime")]
    public DateTime? LastUpdateDateTime { get; set; }

    [Column("fld_LastUpdateUserId")]
    [StringLength(100)]
    public string? LastUpdateUserId { get; set; }
}
