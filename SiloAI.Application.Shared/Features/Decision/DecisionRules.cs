using System.Text.Json;

namespace SiloAI.Application.Shared.Features;

/// <summary>Pure rules of decision requests, answers and model assignment (shared by UI, API and tests).</summary>
public static class DecisionRules
{
    public const string Noul = "noul";
    public const string Choice = "choice";
    public const string Score = "score";
    public const string Refusal = "refusal";

    public const int MaxQuestions = 50;
    public const int MaxQuestionIdLength = 100;
    public const int MaxPayloadChars = 200_000;
    public const int MaxChoices = 255;
    public const int MaxLevels = 10;

    /// <summary>A decision model serves only the decision feature, and that feature takes only decision models.</summary>
    public static string? ValidateAssignment(AiModelKind kind, UsageFeature feature)
        => (kind == AiModelKind.DecisionMaking) == (feature == UsageFeature.DecisionMaking)
            ? null
            : "A decision-making model can only be assigned to the decision-making feature, and that feature only accepts such a model.";

    /// <summary>Null when the request can be sent to the provider, otherwise what is wrong with it.</summary>
    public static string? Validate(DecisionRequest request)
    {
        if (!HasContent(request.State))
            return "state is required: a non-empty string, object or array.";

        if (request.Questions is not { Count: > 0 })
            return "At least one question is required.";

        if (request.Questions.Count > MaxQuestions)
            return $"At most {MaxQuestions} questions are allowed.";

        long size = request.State.GetRawText().Length;

        foreach (var (id, question) in request.Questions)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Length > MaxQuestionIdLength)
                return $"Every question needs an id of 1 to {MaxQuestionIdLength} characters.";

            if (question is null)
                return $"Question '{id}' is empty.";

            var error = ValidateQuestion(question);

            if (error is not null)
                return $"Question '{id}': {error}";

            size += id.Length
                    + (question.Instructions?.GetRawText().Length ?? 0)
                    + (question.Criteria?.GetRawText().Length ?? 0);
        }

        return size > MaxPayloadChars ? $"The request is larger than {MaxPayloadChars} characters." : null;
    }

    private static string? ValidateQuestion(DecisionQuestionDto question)
    {
        var instructions = question.Instructions is { } i && HasContent(i);
        var criteria = question.Criteria is { ValueKind: not (JsonValueKind.Null or JsonValueKind.Undefined) } c
            ? c
            : (JsonElement?)null;

        switch (question.Type)
        {
            case Noul:
                if (criteria is null)
                    return instructions ? null : "a noul question needs instructions or criteria.";

                return criteria.Value.ValueKind == JsonValueKind.Object
                       && criteria.Value.EnumerateObject().Any()
                       && criteria.Value.EnumerateObject().All(p => p.Name is "true" or "false")
                    ? null
                    : "noul criteria must be an object with the keys \"true\" and/or \"false\".";

            case Choice:
                if (criteria is not { ValueKind: JsonValueKind.Object } choices)
                    return "a choice question needs a criteria object of key and description.";

                var keys = choices.EnumerateObject().Select(p => p.Name).ToList();

                return keys.Count is >= 2 and <= MaxChoices && keys.Distinct().Count() == keys.Count
                       && keys.All(k => !string.IsNullOrWhiteSpace(k))
                    ? null
                    : $"a choice question needs 2 to {MaxChoices} distinct choices.";

            case Score:
                return criteria is { ValueKind: JsonValueKind.Array } levels
                       && levels.GetArrayLength() is >= 2 and <= MaxLevels
                    ? null
                    : $"a score question needs a criteria array of 2 to {MaxLevels} levels, lowest first.";

            default:
                return "type must be noul, choice or score.";
        }
    }

    private static bool HasContent(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => !string.IsNullOrWhiteSpace(value.GetString()),
        JsonValueKind.Object => value.EnumerateObject().Any(),
        JsonValueKind.Array => value.GetArrayLength() > 0,
        _ => false
    };

    /// <summary>
    /// Reads the provider's "answers". Every question must be answered with its own type (or refused);
    /// anything else is an invalid response and returns null.
    /// </summary>
    public static Dictionary<string, DecisionAnswerDto>? ParseAnswers(
        string responseText, IReadOnlyDictionary<string, DecisionQuestionDto> questions)
    {
        try
        {
            using var json = JsonDocument.Parse(responseText);

            if (json.RootElement.ValueKind != JsonValueKind.Object
                || !json.RootElement.TryGetProperty("answers", out var answers)
                || answers.ValueKind != JsonValueKind.Object)
                return null;

            var result = new Dictionary<string, DecisionAnswerDto>();

            foreach (var (id, question) in questions)
            {
                if (!answers.TryGetProperty(id, out var item) || item.ValueKind != JsonValueKind.Object)
                    return null;

                var type = item.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String
                    ? t.GetString()!
                    : question.Type;

                var answer = new DecisionAnswerDto { Type = type, Confidence = Number(item, "confidence") };

                if (type != Refusal)
                {
                    if (type != question.Type)
                        return null;

                    switch (type)
                    {
                        case Noul:
                            answer.Noul = Number(item, Noul);
                            if (answer.Noul is not (>= 0 and <= 1)) return null;
                            break;

                        case Choice:
                            answer.Choice = item.TryGetProperty(Choice, out var choice) && choice.ValueKind == JsonValueKind.String
                                ? choice.GetString()
                                : null;
                            if (answer.Choice is null || question.Criteria is not { } options
                                || !options.TryGetProperty(answer.Choice, out _)) return null;
                            break;

                        default:
                            answer.Score = Number(item, Score);
                            if (answer.Score is null || question.Criteria is not { } levels
                                || answer.Score < 0 || answer.Score > levels.GetArrayLength() - 1) return null;
                            break;
                    }

                    if (item.TryGetProperty("probabilities", out var probabilities) && probabilities.ValueKind == JsonValueKind.Object)
                        answer.Probabilities = probabilities.EnumerateObject()
                            .Where(p => p.Value.ValueKind == JsonValueKind.Number)
                            .ToDictionary(p => p.Name, p => p.Value.GetDouble());
                }

                result[id] = answer;
            }

            return result;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static double? Number(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number
           && value.TryGetDouble(out var number) && double.IsFinite(number)
            ? number
            : null;

    /// <summary>
    /// Turns the admin page's plain-text criteria into the API shape. One entry per line:
    /// noul and choice use "key: description", score uses one level per line, lowest first.
    /// </summary>
    public static JsonElement? BuildCriteria(string type, string? text)
    {
        var lines = (text ?? string.Empty)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (lines.Length == 0)
            return null;

        if (type == Score)
            return JsonSerializer.SerializeToElement(lines);

        var map = new Dictionary<string, string>();

        foreach (var line in lines)
        {
            var colon = line.IndexOf(':');
            var key = (colon < 0 ? line : line[..colon]).Trim();
            map[key] = colon < 0 ? key : line[(colon + 1)..].Trim();
        }

        return JsonSerializer.SerializeToElement(map);
    }
}
