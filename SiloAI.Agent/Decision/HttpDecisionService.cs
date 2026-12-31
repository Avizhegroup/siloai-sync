using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SiloAI.Agent.Rag;
using SiloAI.Application.Shared.Contracts.AiModels;
using SiloAI.Application.Shared.Contracts.DecisionMaking;
using SiloAI.Application.Shared.Features;

namespace SiloAI.Agent.DecisionMaking;

/// <summary>Calls the "/decisions" endpoint of a Liara-compatible AI provider.</summary>
public sealed class HttpDecisionService(
    HttpClient client, IOptions<OpenAIOptions> openAi) : IDecisionService
{
    public async Task<DecisionInvocation> DecideAsync(
        ResolvedAiModel model, DecisionRequest request, CancellationToken cancellationToken)
    {
        var baseUrl = openAi.Value.Endpoint ;

        var apiKey =  openAi.Value.ApiKey ;

        if (!Uri.TryCreate(baseUrl?.TrimEnd('/') + "/decisions", UriKind.Absolute, out var uri))
            throw new InvalidOperationException("An HTTPS DecisionMaking:Endpoint (or OpenAI:Endpoint) and API key are required for decisions.");

        using var message = new HttpRequestMessage(HttpMethod.Post, uri);

        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
      
        message.Content = JsonContent.Create(
            new
            {
                model = model.Identifier,
                state = ProviderState(request.State),
                questions = request.Questions.ToDictionary(q => q.Key, q => ProviderQuestion(q.Value))
            },
            options: new JsonSerializerOptions(JsonSerializerDefaults.Web));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
 
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, 60)));

        try
        {
            using var response = await client.SendAsync(message, timeout.Token);
            var text = await response.Content.ReadAsStringAsync(timeout.Token);

            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException(
                    $"The decision provider returned {(int)response.StatusCode}.", null, response.StatusCode);

            return ReadInvocation(text);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Reported as a provider failure (502), not as an internal error.
            throw new HttpRequestException("The decision provider did not answer in time.");
        }
    }

    internal static string ProviderState(JsonElement state)
        => state.ValueKind == JsonValueKind.String
            ? state.GetString() ?? string.Empty
            : state.GetRawText();

    // The provider answers 500 to a noul question that lacks criteria, although they are optional for our callers.
    private static DecisionQuestionDto ProviderQuestion(DecisionQuestionDto question)
    {
        if (question.Type != DecisionRules.Noul)
            return question;

        var criteria = new Dictionary<string, object> { ["true"] = "Yes", ["false"] = "No" };

        if (question.Criteria is { ValueKind: JsonValueKind.Object } given)
        {
            foreach (var criterion in given.EnumerateObject())
                criteria[criterion.Name] = criterion.Value;
        }

        return new DecisionQuestionDto
        {
            Type = question.Type,
            Instructions = question.Instructions,
            Criteria = JsonSerializer.SerializeToElement(criteria)
        };
    }

    internal static DecisionInvocation ReadInvocation(string text)
    {
        long? input = null;
        long cached = 0, output = 0;

        try
        {
            using var json = JsonDocument.Parse(text);

            if (json.RootElement.ValueKind == JsonValueKind.Object
                && json.RootElement.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
            {
                input = Count(usage, "input_tokens") ?? Count(usage, "prompt_tokens");
                output = Count(usage, "output_tokens") ?? Count(usage, "completion_tokens") ?? 0;

                if (usage.TryGetProperty("input_tokens_details", out var details) && details.ValueKind == JsonValueKind.Object)
                    cached = Count(details, "cached_tokens") ?? 0;
            }
        }
        catch (JsonException)
        {
            // The caller reports an invalid response; there is no usage to bill.
        }

        return new DecisionInvocation(text, input, cached, output);
    }

    private static long? Count(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number
           && value.TryGetInt64(out var count) && count >= 0 ? count : null;
}
