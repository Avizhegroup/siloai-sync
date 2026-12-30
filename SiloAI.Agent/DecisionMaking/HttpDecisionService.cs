using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SiloAI.Agent.Rag;
using SiloAI.Application.Shared.Contracts.AiModels;
using SiloAI.Application.Shared.Contracts.DecisionMaking;
using SiloAI.Application.Shared.Features;

namespace SiloAI.Agent.DecisionMaking;

/// <summary>Calls the "/decisions" endpoint of a Liara-compatible AI provider.</summary>
public sealed class HttpDecisionService(
    HttpClient client, IOptions<OpenAIOptions> openAi, IOptions<DecisionOptions> options,
    ILogger<HttpDecisionService> logger) : IDecisionService
{
    private const int MaxErrorBodyChars = 4096;

    public async Task<DecisionInvocation> DecideAsync(
        ResolvedAiModel model, DecisionRequest request, CancellationToken cancellationToken)
    {
        var baseUrl = string.IsNullOrWhiteSpace(options.Value.Endpoint) ? openAi.Value.Endpoint : options.Value.Endpoint;
        var apiKey = string.IsNullOrWhiteSpace(options.Value.ApiKey) ? openAi.Value.ApiKey : options.Value.ApiKey;

        if (!Uri.TryCreate(baseUrl?.TrimEnd('/') + "/decisions", UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("An HTTPS DecisionMaking:Endpoint (or OpenAI:Endpoint) and API key are required for decisions.");

        using var message = new HttpRequestMessage(HttpMethod.Post, uri);
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        message.Content = JsonContent.Create(
            new
            {
                model = model.Identifier,
                state = ProviderState(request.State),
                questions = request.Questions
            },
            options: new JsonSerializerOptions(JsonSerializerDefaults.Web));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, options.Value.TimeoutSeconds)));

        try
        {
            using var response = await client.SendAsync(message, timeout.Token);
            var text = await response.Content.ReadAsStringAsync(timeout.Token);

            if (!response.IsSuccessStatusCode)
            {
                if (options.Value.LogProviderErrorBody)
                    logger.LogWarning(
                        "Decision provider returned {StatusCode}. Sensitive response body (truncated: {Truncated}): {ProviderErrorBody}",
                        (int)response.StatusCode, text.Length > MaxErrorBodyChars,
                        text[..Math.Min(text.Length, MaxErrorBodyChars)]);

                throw new HttpRequestException(
                    $"The decision provider returned {(int)response.StatusCode}.", null, response.StatusCode);
            }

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
