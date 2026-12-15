namespace SiloAI.Domains;

/// <summary>
/// A group of customers that share RAG knowledge. Every customer belongs to exactly one workspace;
/// every RAG document belongs to a workspace (never directly to a customer); an instruction belongs
/// to a workspace and may additionally be limited to one customer of it. API keys, usage and all
/// financial data stay with the customer and are not affected by workspaces.
/// </summary>
[Table("tbl_AiWorkspaces")]
public class Workspace
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    [Column("fld_Id")]
    public int Id { get; set; }

    [Required]
    [Column("fld_Name")]
    [StringLength(200)]
    public string Name { get; set; } = string.Empty;

    [Column("fld_Description")]
    [StringLength(1000)]
    public string? Description { get; set; }

    [Column("fld_CreatedAt")]
    public DateTime CreatedAt { get; set; }

    public ICollection<Customer> Customers { get; set; } = new List<Customer>();
}
