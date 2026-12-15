namespace SiloAI.Application.Shared.Features;

public class AiModelDto
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public string Identifier { get; set; }
    public AiModelKind Kind { get; set; }

    public bool SupportsTextInput { get; set; }
    public bool SupportsTextOutput { get; set; }
    public bool SupportsImageInput { get; set; }
    public bool SupportsImageOutput { get; set; }
    public bool SupportsFileInput { get; set; }
    public bool SupportsFileOutput { get; set; }
    public bool SupportsVoiceInput { get; set; }
    public bool SupportsVoiceOutput { get; set; }

    /// <summary>Video-generation models: accepts a source video (remix / continue) besides the prompt.</summary>
    public bool SupportsVideoInput { get; set; }

    /// <summary>Video-generation models: produces a video (always true for that kind).</summary>
    public bool SupportsVideoOutput { get; set; }

    public int? EmbeddingDimensions { get; set; }
    public bool IsDefaultRagModel { get; set; }

    /// <summary>Text-to-speech models: comma-separated voices this model supports (first = default).</summary>
    public string? Voices { get; set; }

    /// <summary><see cref="Voices"/> as a list.</summary>
    public IReadOnlyList<string> VoiceList => AiModelVoices.Parse(Voices);

    public decimal InputPricePerMillionTokens { get; set; }
    public decimal OutputPricePerMillionTokens { get; set; }
    public decimal CachedInputPricePerMillionTokens { get; set; }

    /// <summary>Image-generation models: USD per generated image (0 = billed by tokens only).</summary>
    public decimal PricePerImageUsd { get; set; }

    /// <summary>Speech-to-text models: USD per minute of audio (0 = billed by tokens only).</summary>
    public decimal PricePerAudioMinuteUsd { get; set; }

    /// <summary>Text-to-speech models: USD per 1,000,000 characters.</summary>
    public decimal PricePerMillionCharactersUsd { get; set; }

    /// <summary>Video-generation models: USD per generated second of video.</summary>
    public decimal PricePerVideoSecondUsd { get; set; }

    /// <summary>Video-generation models: the durations (seconds) offered, comma separated (null = the standard list).</summary>
    public string? VideoDurations { get; set; }

    /// <summary>Video-generation models: the price per second of each resolution, e.g. "480p=0.02,1080p=0.14" (null = the default price for all).</summary>
    public string? VideoPrices { get; set; }

    /// <summary>Video-generation models: the sizes offered, comma separated, e.g. "1280x720" (null = the standard list).</summary>
    public string? VideoSizes { get; set; }

    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Shared shape for both create and update — an id of Guid.Empty means "create new".</summary>
public class UpsertAiModelRequest
{
    public Guid Id { get; set; }

    [Required, StringLength(200)]
    public string Name { get; set; }

    [Required, StringLength(300)]
    public string Identifier { get; set; }

    public AiModelKind Kind { get; set; }

    public bool SupportsTextInput { get; set; }
    public bool SupportsTextOutput { get; set; }
    public bool SupportsImageInput { get; set; }
    public bool SupportsImageOutput { get; set; }
    public bool SupportsFileInput { get; set; }
    public bool SupportsFileOutput { get; set; }
    public bool SupportsVoiceInput { get; set; }
    public bool SupportsVoiceOutput { get; set; }
    public bool SupportsVideoInput { get; set; }

    public int? EmbeddingDimensions { get; set; }

    /// <summary>Text-to-speech models only: comma/newline-separated voice names this model supports (first = default).</summary>
    public string? Voices { get; set; }

    [Range(0, double.MaxValue)]
    public decimal InputPricePerMillionTokens { get; set; }

    [Range(0, double.MaxValue)]
    public decimal OutputPricePerMillionTokens { get; set; }

    [Range(0, double.MaxValue)]
    public decimal CachedInputPricePerMillionTokens { get; set; }

    /// <summary>Image-generation models: USD per generated image (0 = billed by tokens only).</summary>
    public decimal PricePerImageUsd { get; set; }

    /// <summary>Speech-to-text models: USD per minute of audio (0 = billed by tokens only).</summary>
    public decimal PricePerAudioMinuteUsd { get; set; }

    /// <summary>Text-to-speech models: USD per 1,000,000 characters.</summary>
    public decimal PricePerMillionCharactersUsd { get; set; }

    /// <summary>Video-generation models: USD per generated second of video.</summary>
    public decimal PricePerVideoSecondUsd { get; set; }

    /// <summary>Video-generation models only: the durations (seconds) offered, comma separated, e.g. "4,8,12".</summary>
    public string? VideoDurations { get; set; }

    /// <summary>Video-generation models only: USD per second for each resolution, e.g. "480p=0.02,1080p=0.14"; sizes without an entry cost <see cref="PricePerVideoSecondUsd"/>.</summary>
    public string? VideoPrices { get; set; }

    /// <summary>Video-generation models only: the sizes offered, comma separated, e.g. "1280x720,720x1280".</summary>
    public string? VideoSizes { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>One row of the assignment grid: a feature, its currently-resolved model, and whether that's an override or the default.</summary>
public class ModelAssignmentDto
{
    public UsageFeature Feature { get; set; }
    public Guid? AiModelId { get; set; }
    public string? AiModelName { get; set; }

    /// <summary>True when this came from the customer's own row rather than the global default.</summary>
    public bool IsOverride { get; set; }
}

public class SetModelAssignmentRequest
{
    /// <summary>Null means "set the global default for this feature".</summary>
    public int? CustomerId { get; set; }

    public UsageFeature Feature { get; set; }

    [Required]
    public Guid AiModelId { get; set; }
}
