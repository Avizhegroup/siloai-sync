using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SiloAI.Agent.Rag;
using SiloAI.Application.Shared.Contracts.AiModels;
using SiloAI.Domains;
using Xunit;

namespace SiloAI.Tests;

public class NativeRerankInvokerTests
{
    private static readonly ResolvedAiModel Model = new(
        Guid.NewGuid(), "rerank-model", AiModelKind.Reranking, null,
        true, true, false, false, false, false, false, false, 1, 0, 0);

    private sealed class RecordingHandler(string response, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public Uri? Uri { get; private set; }
        public string? Authorization { get; private set; }
        public string? ContentType { get; private set; }
        public string? Body { get; private set; }
        public HttpMethod? Method { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri = request.RequestUri;
            Method = request.Method;
            Authorization = request.Headers.Authorization?.ToString();
            ContentType = request.Content?.Headers.ContentType?.MediaType;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(response, Encoding.UTF8, "application/json") };
        }
    }

    [Fact]
    public async Task Posts_native_request_and_reads_zero_based_results_and_usage()
    {
        var handler = new RecordingHandler("""{"results":[{"index":1,"relevance_score":0.91},{"index":0,"relevance_score":0.13}],"meta":{"billed_units":{"input_tokens":42}}}""");
        var invoker = new HttpRerankInvoker(new HttpClient(handler),
            Options.Create(new OpenAIOptions { Endpoint = "https://example.test/v1", ApiKey = "test-key" }),
            Options.Create(new RagOptions()));

        var result = await invoker.InvokeAsync(Model, "پرسش", ["first", "second"], 2, default);

        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("https://example.test/v1/rerank", handler.Uri!.ToString());
        Assert.Equal("Bearer test-key", handler.Authorization);
        Assert.Equal("application/json", handler.ContentType);
        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("rerank-model", body.RootElement.GetProperty("model").GetString());
        Assert.Equal("پرسش", body.RootElement.GetProperty("query").GetString());
        Assert.Equal(new[] { "first", "second" }, body.RootElement.GetProperty("documents").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(2, body.RootElement.GetProperty("top_n").GetInt32());
        Assert.Equal(42, result.InputTokens);
        var parsed = LlmRagRerankService.ParseResults(result.Text, 2, 2)!;
        Assert.Equal(new[] { 1, 0 }, parsed.Select(i => i.Index));
        Assert.Equal(new[] { 0.91, 0.13 }, parsed.Select(i => i.Score));
    }

    [Fact]
    public async Task Explicit_endpoint_and_key_override_the_shared_settings()
    {
        var handler = new RecordingHandler("""{"results":[],"usage":{"total_tokens":42},"meta":{"billed_units":{"search_units":1}}}""");
        var invoker = new HttpRerankInvoker(new HttpClient(handler),
            Options.Create(new OpenAIOptions { Endpoint = "https://example.test/v1", ApiKey = "shared" }),
            Options.Create(new RagOptions { RerankEndpoint = "https://rerank.example.test/v1/rerank", RerankApiKey = "override" }));

        var result = await invoker.InvokeAsync(Model, "q", ["a", "b"], 2, default);

        Assert.Equal("https://rerank.example.test/v1/rerank", handler.Uri!.ToString());
        Assert.Equal("Bearer override", handler.Authorization);
        Assert.Null(result.InputTokens);
    }

    [Fact]
    public async Task Deserializes_provider_response_with_document_and_usage_details()
    {
        const string json = """
            {"id":"gen-example","model":"qwen/example","provider":"PrimeIntellect",
             "results":[{"index":1,"relevance_score":0.0032667071301145005,"document":{"text":"Synthetic passage"}},
                        {"index":0,"relevance_score":0.00006047669555286873,"document":{"text":"Another passage"}}],
             "usage":{"total_tokens":9667,"cost":0.0019334,"total_cost_toman":773.668135625}}
            """;
        var handler = new RecordingHandler(json);
        var invoker = new HttpRerankInvoker(new HttpClient(handler),
            Options.Create(new OpenAIOptions { Endpoint = "https://example.test/v1", ApiKey = "test-key" }),
            Options.Create(new RagOptions()));

        var invocation = await invoker.InvokeAsync(Model, "query", ["a", "b"], 2, default);
        var dto = JsonSerializer.Deserialize<RerankResponseDto>(invocation.Text)!;

        Assert.Equal("gen-example", dto.Id);
        Assert.Equal("qwen/example", dto.Model);
        Assert.Equal("PrimeIntellect", dto.Provider);
        Assert.Equal(1, dto.Results![0]!.Index);
        Assert.Equal(0.0032667071301145005, dto.Results[0]!.RelevanceScore);
        Assert.Equal("Synthetic passage", dto.Results[0]!.Document!.Text);
        Assert.Equal(0.00006047669555286873, dto.Results[1]!.RelevanceScore);
        Assert.Equal(9667, dto.Usage!.TotalTokens);
        Assert.Equal(0.0019334m, dto.Usage.Cost);
        Assert.Equal(773.668135625m, dto.Usage.TotalCostToman);
        Assert.Equal(9667, invocation.InputTokens);
        var parsed = LlmRagRerankService.ParseResults(invocation.Text, 2, 2)!;
        Assert.Equal(new[] { 1, 0 }, parsed.Select(i => i.Index));
        Assert.Equal(0.00006047669555286873, parsed[1].Score);
    }

    [Theory]
    [InlineData("""{"results":[{"index":"invalid","relevance_score":0.9}],"usage":{"total_tokens":42}}""", 42L)]
    [InlineData("""{"results":[],"usage":{"prompt_tokens":"invalid","total_tokens":42}}""", 42L)]
    [InlineData("""{"results":[],"usage":{"total_tokens":42},"meta":{"billed_units":{"search_units":null}}}""", null)]
    public async Task Preserves_usage_accounting_for_partial_responses(string json, long? expectedInput)
    {
        var invoker = new HttpRerankInvoker(new HttpClient(new RecordingHandler(json)),
            Options.Create(new OpenAIOptions { Endpoint = "https://example.test/v1", ApiKey = "test-key" }),
            Options.Create(new RagOptions()));

        var result = await invoker.InvokeAsync(Model, "query", ["a", "b"], 2, default);

        Assert.Equal(expectedInput, result.InputTokens);
    }

    [Fact]
    public async Task Http_errors_are_exposed_without_provider_body()
    {
        var handler = new RecordingHandler("sensitive response", HttpStatusCode.Unauthorized);
        var invoker = new HttpRerankInvoker(new HttpClient(handler),
            Options.Create(new OpenAIOptions { Endpoint = "https://example.test/v1", ApiKey = "key" }),
            Options.Create(new RagOptions()));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => invoker.InvokeAsync(Model, "q", ["a", "b"], 2, default));
        Assert.Equal(HttpStatusCode.Unauthorized, error.StatusCode);
        Assert.DoesNotContain("sensitive response", error.Message);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("not-json")]
    [InlineData("""{"results":[{"index":0,"relevance_score":0.9}]}""")]
    [InlineData("""{"results":[{"index":0,"relevance_score":0.9},{"index":0,"relevance_score":0.4}]}""")]
    [InlineData("""{"results":[{"index":4,"relevance_score":0.9},{"index":1,"relevance_score":0.4}]}""")]
    [InlineData("""{"results":[{"index":"0","relevance_score":0.9},{"index":1,"relevance_score":0.4}]}""")]
    [InlineData("""{"results":[{"index":0,"relevance_score":1.2},{"index":1,"relevance_score":0.4}]}""")]
    public void Invalid_native_responses_do_not_replace_search_results(string json)
        => Assert.Null(LlmRagRerankService.ParseResults(json, 2, 2));
}
