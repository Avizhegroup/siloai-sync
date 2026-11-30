namespace SiloAI.Domains;

/// <summary>
/// One end user (or any sub-owner) of a customer's own platform. SiloAI does not manage these:
/// the platform decides who they are and sends its own id with each request
/// (<c>X-Related-Account-Id</c>); the row is created the first time that id is seen and exists only
/// so data can be assigned to it. A document that belongs to a related account is visible to that
/// account only (never to other accounts of the customer, never to other customers); a document
/// without one is shared by all of the customer's accounts.
/// </summary>
[Table("tbl_CustomerRelatedAccounts")]
public class CustomerRelatedAccount
{
    [Column("fld_Id")]
    public Guid Id { get; set; }

    [Column("fld_CustomerId")]
    public int CustomerId { get; set; }

    public Customer? Customer { get; set; }

    /// <summary>The platform's own id for this account (for example its user id). Unique per customer.</summary>
    [Required]
    [Column("fld_ExternalId")]
    [StringLength(CustomerRelatedAccountDefaults.ExternalIdMaxLength)]
    public string ExternalId { get; set; } = string.Empty;

    [Column("fld_CreateDateTime")]
    public DateTime CreateDateTime { get; set; }
}

public static class CustomerRelatedAccountDefaults
{
    public const int ExternalIdMaxLength = 200;

    /// <summary>
    /// Chunks live in the vector table, where a nullable column is awkward to filter on, so "no
    /// related account" is stored there as an empty Guid and "no customer" (legacy shared data) as 0.
    /// Everywhere else both are null.
    /// </summary>
    public static Guid ChunkAccountKey(Guid? relatedAccountId) => relatedAccountId ?? Guid.Empty;

    public static int ChunkCustomerKey(int? customerId) => customerId ?? 0;
}
