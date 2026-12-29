using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SiloAI.Application.Shared.Contracts.AiModels;

namespace SiloAI.Agent.Rag;

/// <summary>Calls a Liara/Cohere-compatible native rerank endpoint.</summary>
public sealed class HttpRerankInvoker(HttpClient client, IOptions<OpenAIOptions> openAi, IOptions<RetrievalSufficiencyOptions> sufficiency) : IRerankInvoker
{
    public async Task<RerankInvocation> InvokeAsync(
        ResolvedAiModel model, string query, IReadOnlyList<string> documents, int topK, CancellationToken cancellationToken)
    {
            var endpoint = openAi.Value.Endpoint.TrimEnd('/') + "/rerank";
        var apiKey = string.IsNullOrWhiteSpace(sufficiency.Value.RerankApiKey) ? openAi.Value.ApiKey : sufficiency.Value.RerankApiKey;

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("An HTTPS OpenAI:Endpoint and API key are required for reranking.");

        using var request = new HttpRequestMessage(HttpMethod.Post, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = JsonContent.Create(new { model = model.Identifier, query, documents, top_n = topK });
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var text = await response.Content.ReadAsStringAsync(cancellationToken);

        long? input = null;
        long output = 0;
        try
        {
            var result = JsonSerializer.Deserialize<RerankResponseDto>(text);
            input = NonNegative(result?.Usage?.PromptTokens) ?? NonNegative(result?.Usage?.TotalTokens)
                ?? NonNegative(result?.Meta?.Tokens?.InputTokens);
            output = NonNegative(result?.Meta?.Tokens?.OutputTokens) ?? 0;

            if (result?.Meta?.BilledUnits is { } units && units.SearchUnits.ValueKind != JsonValueKind.Undefined)
                input = null;
            else
                input ??= NonNegative(result?.Meta?.BilledUnits?.InputTokens);
        }
        catch (JsonException)
        {
            // Invalid results must not hide valid usage from the billing path.
            (input, output) = ReadUsageFromPartialResponse(text);
        }

        return new RerankInvocation(text, input, 0, output);
    }

    private static long? NonNegative(long? value) => value is >= 0 ? value : null;

    private static (long? Input, long Output) ReadUsageFromPartialResponse(string text)
    {
        try
        {
            using var json = JsonDocument.Parse(text);
            var root = json.RootElement;
            long? input = null;
            long output = 0;
            if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
                    input = ReadCount(usage, "prompt_tokens") ?? ReadCount(usage, "total_tokens");
                if (root.TryGetProperty("meta", out var meta) && meta.ValueKind == JsonValueKind.Object)
                {
                    if (meta.TryGetProperty("tokens", out var tokens) && tokens.ValueKind == JsonValueKind.Object)
                    {
                        input ??= ReadCount(tokens, "input_tokens");
                        output = ReadCount(tokens, "output_tokens") ?? 0;
                    }
                    if (meta.TryGetProperty("billed_units", out var units) && units.ValueKind == JsonValueKind.Object)
                    {
                        if (units.TryGetProperty("search_units", out _))
                            input = null;
                        else
                            input ??= ReadCount(units, "input_tokens");
                    }
                }
            }
            return (input, output);
        }
        catch (JsonException)
        {
            // The caller reports malformed responses and retains the original search order.
            return (null, 0);
        }
    }

    private static long? ReadCount(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number
           && value.TryGetInt64(out var count) && count >= 0 ? count : null;
}
