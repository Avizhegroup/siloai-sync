using SiloAI.Application.Shared.Contracts.Customers;

namespace SiloAI.Application.Shared.Features;

/// <summary>One video-generation request, as the admin panel and the API show it.</summary>
public class VideoJobDto
{
    public Guid Id { get; set; }
    public VideoJobStatus Status { get; set; }

    /// <summary>0–100 while rendering.</summary>
    public int Progress { get; set; }

    public string Prompt { get; set; } = string.Empty;
    public string ModelIdentifier { get; set; } = string.Empty;
    public int Seconds { get; set; }
    public string Size { get; set; } = string.Empty;

    /// <summary>The earlier job this one modifies (a remix); null otherwise.</summary>
    public Guid? SourceJobId { get; set; }

    /// <summary>Why the job failed (null otherwise).</summary>
    public string? Error { get; set; }

    /// <summary>True once the video is stored: it can be played and downloaded.</summary>
    public bool HasVideo { get; set; }

    public long? OutputBytes { get; set; }

    /// <summary>Seconds of video produced (what was billed).</summary>
    public decimal? ActualSeconds { get; set; }

    /// <summary>What the job cost the customer (null for an admin's job or before it is billed).</summary>
    public decimal? ChargeToman { get; set; }
    public decimal? CostUsd { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

/// <summary>What the model assigned to video generation accepts and offers (shown on the page).</summary>
public class VideoOptionsDto
{
    public string ModelName { get; set; } = string.Empty;
    public List<int> Durations { get; set; } = [];
    public List<string> Sizes { get; set; } = [];
    public bool UsesProviderDefaults { get; set; }
    public bool SupportsImageInput { get; set; }
    public bool SupportsVideoInput { get; set; }

    /// <summary>True when the provider call can carry an uploaded source video (not just a remix).</summary>
    public bool SupportsVideoUpload { get; set; }

    /// <summary>The model's default price per generated second (USD), for sizes without their own price.</summary>
    public decimal PricePerVideoSecondUsd { get; set; }

    /// <summary>The price per generated second (USD) of each size the model offers.</summary>
    public Dictionary<string, decimal> SizePrices { get; set; } = new();
    public long MaxImageBytes { get; set; }
    public long MaxVideoBytes { get; set; }
}

/// <summary>Submits a video job. The caller (customer id, user name) is stamped by the pipeline.</summary>
public class SubmitVideoJobCommand : IRequest<VideoJobDto>, ICustomerBound, IUsernameBound
{
    public string Prompt { get; set; } = string.Empty;
    public int Seconds { get; set; }
    public string Size { get; set; } = string.Empty;

    /// <summary>Remix: modify the finished video of this earlier job (needs a model with video input).</summary>
    public Guid? SourceJobId { get; set; }

    public byte[]? ImageData { get; set; }
    public string? ImageContentType { get; set; }
    public byte[]? VideoData { get; set; }
    public string? VideoContentType { get; set; }

    /// <summary>Client-supplied id making a retried submit return the same job instead of a second one.</summary>
    public Guid? RequestId { get; set; }

    public int? CustomerId { get; set; }

    public string? Username { get; set; }
}

public class GetVideoOptionsQuery : IRequest<VideoOptionsDto>, ICustomerBound
{
    public int? CustomerId { get; set; }
}

public class GetVideoJobsQuery : IRequest<List<VideoJobDto>>;

public class GetVideoJobQuery : IRequest<VideoJobDto?>
{
    public Guid Id { get; set; }
}

public class DeleteVideoJobCommand : IRequest<bool>
{
    public Guid Id { get; set; }
}
