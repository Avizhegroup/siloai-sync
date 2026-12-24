using System.Text.Json;
using System.Text.Json.Serialization;

namespace SiloAI.Agent.Rag;

/// <summary>Response returned by a native rerank endpoint.</summary>
public sealed class RerankResponseDto
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("model")]
    public string? Model { get; set; }

    [JsonPropertyName("provider")]
    public string? Provider { get; set; }

    [JsonPropertyName("results")]
    public List<RerankResultDto?>? Results { get; set; }

    [JsonPropertyName("usage")]
    public RerankUsageDto? Usage { get; set; }

    [JsonPropertyName("meta")]
    public RerankMetaDto? Meta { get; set; }
}

public sealed class RerankResultDto
{
    [JsonPropertyName("index")]
    public int? Index { get; set; }

    [JsonPropertyName("relevance_score")]
    public double? RelevanceScore { get; set; }

    [JsonPropertyName("document")]
    public RerankDocumentDto? Document { get; set; }
}

public sealed class RerankDocumentDto
{
    [JsonPropertyName("text")]
    public string? Text { get; set; }
}

public sealed class RerankUsageDto
{
    [JsonPropertyName("total_tokens")]
    public long? TotalTokens { get; set; }

    [JsonPropertyName("prompt_tokens")]
    public long? PromptTokens { get; set; }

    [JsonPropertyName("cost")]
    public decimal? Cost { get; set; }

    [JsonPropertyName("total_cost_toman")]
    public decimal? TotalCostToman { get; set; }
}

public sealed class RerankMetaDto
{
    [JsonPropertyName("tokens")]
    public RerankTokenCountsDto? Tokens { get; set; }

    [JsonPropertyName("billed_units")]
    public RerankBilledUnitsDto? BilledUnits { get; set; }
}

public sealed class RerankTokenCountsDto
{
    [JsonPropertyName("input_tokens")]
    public long? InputTokens { get; set; }

    [JsonPropertyName("output_tokens")]
    public long? OutputTokens { get; set; }
}

public sealed class RerankBilledUnitsDto
{
    [JsonPropertyName("input_tokens")]
    public long? InputTokens { get; set; }

    [JsonPropertyName("search_units")]
    public JsonElement SearchUnits { get; set; }
}
