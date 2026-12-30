using System.Text.Json;
using System.Text.Json.Serialization;
using SiloAI.Application.Shared.Contracts.Customers;

namespace SiloAI.Application.Shared.Features;

/// <summary>One typed question of a decision request.</summary>
public class DecisionQuestionDto
{
    /// <summary>"noul" (yes/no), "choice" (one of several keys) or "score" (ordered levels).</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>What to decide: a string, or a JSON object.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Instructions { get; set; }

    /// <summary>noul: {"true":..,"false":..}; choice: {key: description}; score: [lowest, ..., highest].</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Criteria { get; set; }
}

/// <summary>Body of POST api/decisions.</summary>
public class DecisionRequest
{
    /// <summary>The content to decide about: a string, object or array.</summary>
    public JsonElement State { get; set; }

    /// <summary>Questions keyed by an id of your choice; each answer comes back under the same id.</summary>
    public Dictionary<string, DecisionQuestionDto> Questions { get; set; } = [];

    /// <summary>Client-supplied id making a retried identical request idempotent (never charged twice).</summary>
    public Guid? RequestId { get; set; }
}

public class DecisionCommand : DecisionRequest, IRequest<DecisionResponse>, ICustomerBound
{
    /// <summary>Filled from the authenticated caller, never from the client.</summary>
    [JsonIgnore]
    public int? CustomerId { get; set; }
}

public class DecisionAnswerDto
{
    /// <summary>"noul", "choice", "score" or "refusal" (the model declined this question).</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>noul answers: the probability of "true", 0 to 1.</summary>
    public double? Noul { get; set; }

    /// <summary>choice answers: the winning key.</summary>
    public string? Choice { get; set; }

    /// <summary>score answers: the probability-weighted level, counted from 0.</summary>
    public double? Score { get; set; }

    public double? Confidence { get; set; }

    public Dictionary<string, double>? Probabilities { get; set; }
}

public class DecisionResponse
{
    public string Model { get; set; } = string.Empty;
    public Dictionary<string, DecisionAnswerDto> Answers { get; set; } = [];
    public ChatTokenUsageDto TokenUsage { get; set; } = new();

    /// <summary>What this request cost. Null when the call was not billed.</summary>
    public RequestPriceDto? Price { get; set; }
}
