using Microsoft.Extensions.VectorData;

namespace SiloAI.Domains;

[Table("tbl_RagDocumentChunks")]
public class RagDocumentChunk
{
    [Column("fld_Id")]
    [VectorStoreKey(StorageName = "fld_Id")]
    public Guid Id { get; set; }

    [Column("fld_DocumentId")]
    [VectorStoreData(StorageName = "fld_DocumentId")]
    public Guid DocumentId { get; set; }

    public RagDocument? Document { get; set; }

    /// <summary>
    /// Copies of the document's owner so the vector search can filter on the chunk itself, whatever
    /// the DocType / Key filters end up being: <see cref="CustomerId"/> (0 = legacy shared document,
    /// no customer) and <see cref="RelatedAccountId"/> (empty = shared by the customer's accounts).
    /// See <see cref="CustomerRelatedAccountDefaults"/>.
    /// </summary>
    [Column("fld_CustomerId")]
    [VectorStoreData(StorageName = "fld_CustomerId")]
    public int CustomerId { get; set; }

    [Column("fld_RelatedAccountId")]
    [VectorStoreData(StorageName = "fld_RelatedAccountId")]
    public Guid RelatedAccountId { get; set; }

    [Column("fld_ChunkIndex")]
    [VectorStoreData(StorageName = "fld_ChunkIndex")]
    public int ChunkIndex { get; set; }

    [Required]
    [Column("fld_Content")]
    [VectorStoreData(StorageName = "fld_Content")]
    public string Content { get; set; }

    [Column("fld_TokenCount")]
    [VectorStoreData(StorageName = "fld_TokenCount")]
    public int TokenCount { get; set; }

    [Column("fld_CreateDateTime")]
    [VectorStoreData(StorageName = "fld_CreateDateTime")]
    public DateTime CreateDateTime { get; set; }

    /// <summary>
    /// Stored in SQL Server 2025 as a native VECTOR(N) column. Excluded from the EF model;
    /// read and written exclusively through Microsoft.Extensions.VectorData
    /// (VectorStoreCollection&lt;Guid, RagDocumentChunk&gt;) by both the indexing service and
    /// the search service.
    /// </summary>
    [NotMapped]
    [VectorStoreVector(1536, StorageName = "fld_Embedding", DistanceFunction = DistanceFunction.CosineDistance)]
    public float[]? Embedding { get; set; }
}
