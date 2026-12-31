using System.Text.Encodings.Web;
using System.Text.Json;

namespace SiloAI.Application.Shared.Features;

/// <summary>Pure rules of the pre-retrieval gate. The question is fixed on purpose: thresholds depend on its wording.</summary>
public static class RetrievalGateRules
{
    public const string QuestionId = "needs_knowledge";

    public const string Question =
         "Must the company's documents be searched to answer the message?";

    public const string NeedsCriterion =
        "A question, request, problem report or follow-up that may need the company's documents.";

    public const string NoNeedCriterion =
        "Greeting, thanks, farewell, acknowledgement or small talk that asks for no information.";

    private static readonly JsonSerializerOptions StateJson =
        new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public const double DefaultThreshold = 0.2;
    public const double MaxThreshold = 0.5;
    public const int MaxScopeLength = 1000;
    public const int MaxGatedMessageLength = 2000;
    public const int MaxExchangeLength = 1500;
    public const int TimeoutSeconds = 5;

    public static string? Validate(double threshold, string? scope)
    {
        if (!(threshold >= 0 && threshold <= MaxThreshold))
            return $"آستانه باید بین ۰ و {MaxThreshold} باشد.";

        return scope?.Length > MaxScopeLength
            ? $"دامنه دانش حداکثر {MaxScopeLength} نویسه است."
            : null;
    }

    /// <summary>Long messages and messages with files always search: the gate would judge only part of them.</summary>
    public static bool CanGate(string? message, int attachmentCount)
        => attachmentCount == 0
           && !string.IsNullOrWhiteSpace(message)
           && message.Length <= MaxGatedMessageLength;

    /// <summary>Skip only on a clear "no". No score (failure or refusal) always searches.</summary>
    public static bool ShouldSkip(double? score, double threshold) => score is { } value && value < threshold;

    public static DecisionCommand BuildCommand(int? customerId, string message, string? previousExchange, string? scope)
    {
        var state = new Dictionary<string, string>();

        if (!string.IsNullOrWhiteSpace(scope))
            state["knowledge_scope"] = scope.Trim();

        if (!string.IsNullOrWhiteSpace(previousExchange))
            state["previous"] = previousExchange;

        state["message"] = message;

        return new DecisionCommand
        {
            CustomerId = customerId,
            State = JsonSerializer.SerializeToElement(state, StateJson),
            Questions = new Dictionary<string, DecisionQuestionDto>
            {
                [QuestionId] = new()
                {
                    Type = DecisionRules.Noul,
                    Instructions = JsonSerializer.SerializeToElement(Question),
                    Criteria = JsonSerializer.SerializeToElement(new Dictionary<string, string>
                    {
                        ["true"] = NeedsCriterion,
                        ["false"] = NoNeedCriterion
                    })
                }
            }
        };
    }

    /// <summary>The last turn, shortened, so follow-ups such as "and the second one?" can be judged.</summary>
    public static string BuildExchange(string message, string? answer)
        => $"user: {Cut(message, MaxExchangeLength / 2)}\nassistant: {Cut(answer, MaxExchangeLength / 2 - 20)}";

    private static string Cut(string? value, int length)
        => string.IsNullOrEmpty(value) ? string.Empty : value.Length <= length ? value : value[..length];
}
