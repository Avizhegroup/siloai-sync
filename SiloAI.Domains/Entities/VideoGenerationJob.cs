namespace SiloAI.Domains;

public enum VideoJobStatus
{
    /// <summary>Saved, not yet sent to the provider.</summary>
    Queued = 1,

    /// <summary>Sent to the provider; being rendered.</summary>
    InProgress = 2,

    /// <summary>Rendered, stored and billed: the video can be played and downloaded.</summary>
    Completed = 3,

    /// <summary>Refused or failed at the provider, timed out, or could not be paid for. Nothing is billed.</summary>
    Failed = 4
}

/// <summary>
/// One video-generation request. Rendering takes minutes, so the request is saved as a job; a
/// background worker sends it to the provider, polls it, stores the finished video and bills the
/// customer for the seconds actually produced. API keys, usage and the ledger stay with the customer
/// (<see cref="CustomerId"/>); an admin's own jobs have no customer and are not billed.
/// </summary>
[Table("tbl_VideoGenerationJobs")]
public class VideoGenerationJob
{
    [Key]
    [Column("fld_Id")]
    public Guid Id { get; set; }

    /// <summary>The customer billed for (and owning) the job; null = an admin's unbilled job.</summary>
    [Column("fld_CustomerId")]
    public int? CustomerId { get; set; }

    /// <summary>Who asked: the admin's user name or the customer's name, for the audit trail.</summary>
    [Required]
    [Column("fld_OwnerKey")]
    [StringLength(200)]
    public string OwnerKey { get; set; } = string.Empty;

    [Column("fld_AiModelId")]
    public Guid AiModelId { get; set; }

    [Required]
    [Column("fld_ModelIdentifier")]
    [StringLength(200)]
    public string ModelIdentifier { get; set; } = string.Empty;

    [Required]
    [Column("fld_Prompt")]
    [StringLength(4000)]
    public string Prompt { get; set; } = string.Empty;

    /// <summary>Requested duration in seconds.</summary>
    [Column("fld_Seconds")]
    public int Seconds { get; set; }

    /// <summary>Requested size, e.g. "1280x720".</summary>
    [Required]
    [Column("fld_Size")]
    [StringLength(20)]
    public string Size { get; set; } = string.Empty;

    [Column("fld_Status")]
    public VideoJobStatus Status { get; set; }

    /// <summary>0-100, as reported by the provider while rendering.</summary>
    [Column("fld_Progress")]
    public int Progress { get; set; }

    /// <summary>The provider's id of the video (set once the job was sent).</summary>
    [Column("fld_ProviderVideoId")]
    [StringLength(200)]
    public string? ProviderVideoId { get; set; }

    /// <summary>Remix: the earlier job whose video this one modifies.</summary>
    [Column("fld_SourceJobId")]
    public Guid? SourceJobId { get; set; }

    /// <summary>Remix: the provider id of the source video (copied from the source job when this one was submitted).</summary>
    [Column("fld_SourceProviderVideoId")]
    [StringLength(200)]
    public string? SourceProviderVideoId { get; set; }

    /// <summary>Stored name of the uploaded reference image (kept only until the job is sent).</summary>
    [Column("fld_InputImageFile")]
    [StringLength(200)]
    public string? InputImageFile { get; set; }

    [Column("fld_InputImageContentType")]
    [StringLength(100)]
    public string? InputImageContentType { get; set; }

    /// <summary>Stored name of the uploaded source video (kept only until the job is sent).</summary>
    [Column("fld_InputVideoFile")]
    [StringLength(200)]
    public string? InputVideoFile { get; set; }

    [Column("fld_InputVideoContentType")]
    [StringLength(100)]
    public string? InputVideoContentType { get; set; }

    /// <summary>Stored name of the finished video.</summary>
    [Column("fld_OutputFile")]
    [StringLength(200)]
    public string? OutputFile { get; set; }

    [Column("fld_OutputContentType")]
    [StringLength(100)]
    public string? OutputContentType { get; set; }

    [Column("fld_OutputBytes")]
    public long? OutputBytes { get; set; }

    /// <summary>Seconds of video the provider reports it produced (what is billed).</summary>
    [Column("fld_ActualSeconds", TypeName = "decimal(18,3)")]
    public decimal? ActualSeconds { get; set; }

    [Column("fld_Error")]
    [StringLength(1000)]
    public string? Error { get; set; }

    /// <summary>What the job cost the customer (null until billed or for an admin).</summary>
    [Column("fld_CostUsd", TypeName = "decimal(18,8)")]
    public decimal? CostUsd { get; set; }

    [Column("fld_ChargeToman", TypeName = "decimal(18,2)")]
    public decimal? ChargeToman { get; set; }

    /// <summary>Client-supplied id making a retried submit idempotent (the same job is returned).</summary>
    [Column("fld_RequestId")]
    public Guid? RequestId { get; set; }

    /// <summary>Consecutive failed status checks; the job fails when it reaches the limit.</summary>
    [Column("fld_PollFailures")]
    public int PollFailures { get; set; }

    [Column("fld_CreatedAt")]
    public DateTime CreatedAt { get; set; }

    [Column("fld_UpdatedAt")]
    public DateTime UpdatedAt { get; set; }

    [Column("fld_CompletedAt")]
    public DateTime? CompletedAt { get; set; }
}
