using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SiloAI.Agent.DecisionMaking;
using SiloAI.Agent.Rag;
using SiloAI.Application.Api;
using SiloAI.Application.Api.Features;
using SiloAI.Application.Shared.Contracts.AiModels;
using SiloAI.Application.Shared.Contracts.DecisionMaking;
using SiloAI.Application.Shared.Contracts.Financial;
using SiloAI.Application.Shared.Features;
using SiloAI.Domains;
using Xunit;

namespace SiloAI.Tests;

public class DecisionMakingTests
{
    private const string Answer = """
        {"answers":{
          "is_philosophical":{"type":"noul","noul":0.97},
          "complexity":{"type":"choice","choice":"high","confidence":0.8,"probabilities":{"low":0.05,"high":0.95}}},
         "usage":{"input_tokens":120,"output_tokens":0,"input_tokens_details":{"cached_tokens":20}}}
        """;

    private static JsonElement Json(string json) => JsonSerializer.Deserialize<JsonElement>(json);

    private static DecisionCommand Command(int? customerId = 7) => new()
    {
        CustomerId = customerId,
        State = Json("\"معنای زندگی چیست؟\""),
        Questions = new()
        {
            ["is_philosophical"] = new() { Type = "noul", Instructions = Json("\"فلسفی؟\"") },
            ["complexity"] = new() { Type = "choice", Criteria = Json("""{"low":"ساده","high":"پیچیده"}""") }
        }
    };

    // ---------- rules ----------

    [Fact]
    public void A_well_formed_request_is_accepted() => Assert.Null(DecisionRules.Validate(Command()));

    [Theory]
    [InlineData("noul", null, null)]
    [InlineData("noul", null, """{"yes":"a"}""")]
    [InlineData("choice", "\"x\"", """{"only":"one"}""")]
    [InlineData("score", "\"x\"", """["one"]""")]
    [InlineData("score", "\"x\"", """{"a":"b","c":"d"}""")]
    [InlineData("other", "\"x\"", null)]
    public void A_malformed_question_is_refused(string type, string? instructions, string? criteria)
    {
        var command = Command();
        command.Questions = new()
        {
            ["q"] = new()
            {
                Type = type,
                Instructions = instructions is null ? null : Json(instructions),
                Criteria = criteria is null ? null : Json(criteria)
            }
        };

        Assert.NotNull(DecisionRules.Validate(command));
    }

    [Fact]
    public void State_and_questions_are_required()
    {
        var noState = Command();
        noState.State = default;
        var noQuestions = Command();
        noQuestions.Questions = [];
        var huge = Command();
        huge.State = JsonSerializer.SerializeToElement(new string('a', DecisionRules.MaxPayloadChars + 1));

        Assert.NotNull(DecisionRules.Validate(noState));
        Assert.NotNull(DecisionRules.Validate(noQuestions));
        Assert.NotNull(DecisionRules.Validate(huge));
    }

    [Fact]
    public void Answers_are_parsed_including_score_and_refusal()
    {
        var questions = new Dictionary<string, DecisionQuestionDto>
        {
            ["s"] = new() { Type = "score", Criteria = Json("""["a","b","c"]""") },
            ["r"] = new() { Type = "noul" }
        };

        var answers = DecisionRules.ParseAnswers("""{"answers":{"s":{"type":"score","score":1.5},"r":{"type":"refusal"}}}""", questions)!;

        Assert.Equal(1.5, answers["s"].Score);
        Assert.Equal("refusal", answers["r"].Type);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"answers":{"is_philosophical":{"type":"noul","noul":2}}}""")]
    [InlineData("""{"answers":{"is_philosophical":{"type":"noul","noul":0.5}}}""")]
    [InlineData("""{"answers":{"is_philosophical":{"type":"noul","noul":0.5},"complexity":{"type":"choice","choice":"unknown"}}}""")]
    public void Invalid_or_incomplete_answers_are_rejected(string response)
        => Assert.Null(DecisionRules.ParseAnswers(response, Command().Questions));

    [Fact]
    public void Plain_text_criteria_become_the_api_shape()
    {
        Assert.Equal("ساده", DecisionRules.BuildCriteria("choice", "low: ساده\r\nhigh: پیچیده")!.Value.GetProperty("low").GetString());
        Assert.Equal(2, DecisionRules.BuildCriteria("score", "bad\ngood")!.Value.GetArrayLength());
        Assert.Null(DecisionRules.BuildCriteria("noul", "  "));
    }

    [Theory]
    [InlineData(AiModelKind.DecisionMaking, UsageFeature.DecisionMaking, true)]
    [InlineData(AiModelKind.Normal, UsageFeature.SupportChat, true)]
    [InlineData(AiModelKind.Normal, UsageFeature.DecisionMaking, false)]
    [InlineData(AiModelKind.DecisionMaking, UsageFeature.SupportChat, false)]
    public void Decision_models_and_the_decision_feature_only_match_each_other(AiModelKind kind, UsageFeature feature, bool allowed)
        => Assert.Equal(allowed, DecisionRules.ValidateAssignment(kind, feature) is null);

    // ---------- HTTP ----------

    private sealed class Handler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public Uri? Url { get; private set; }
        public string? Body { get; private set; }
        public string? Authorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Url = request.RequestUri;
            Authorization = request.Headers.Authorization?.ToString();
            Body = await request.Content!.ReadAsStringAsync(ct);

            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class CapturingLogger : ILogger<HttpDecisionService>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
    }

    private static HttpDecisionService Service(Handler handler, string? endpoint = "https://ai.example/v1/",
        DecisionOptions? options = null, ILogger<HttpDecisionService>? logger = null)
        => new(new HttpClient(handler),
            Options.Create(new OpenAIOptions { Endpoint = endpoint, ApiKey = "key" }),
            Options.Create(options ?? new DecisionOptions()), logger ?? NullLogger<HttpDecisionService>.Instance);

    private static ResolvedAiModel Model(AiModelKind kind = AiModelKind.DecisionMaking)
        => new(Guid.NewGuid(), "openai/gpt-6-luna-decisions", kind, null,
            true, true, false, false, false, false, false, false, 1m, 1m, 1m);

    [Fact]
    public async Task The_call_uses_the_provider_format()
    {
        var handler = new Handler(HttpStatusCode.OK, Answer);

        var result = await Service(handler).DecideAsync(Model(), Command(), default);

        Assert.Equal("https://ai.example/v1/decisions", handler.Url!.ToString());
        Assert.Equal("Bearer key", handler.Authorization);
        var sent = Json(handler.Body!);
        Assert.Equal("openai/gpt-6-luna-decisions", sent.GetProperty("model").GetString());
        Assert.Equal("معنای زندگی چیست؟", sent.GetProperty("state").GetString());
        var question = sent.GetProperty("questions").GetProperty("is_philosophical");
        Assert.Equal("noul", question.GetProperty("type").GetString());
        Assert.False(question.TryGetProperty("criteria", out _));
        Assert.False(sent.TryGetProperty("customerId", out _));
        Assert.Equal(120, result.InputTokens);
        Assert.Equal(20, result.CachedInputTokens);
    }

    [Fact]
    public async Task A_provider_error_or_insecure_endpoint_fails()
    {
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Service(new Handler(HttpStatusCode.BadRequest, "{}")).DecideAsync(Model(), Command(), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Service(new Handler(HttpStatusCode.OK, Answer), "http://ai.example/v1").DecideAsync(Model(), Command(), default));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Provider_error_details_are_logged_only_when_enabled_and_not_exposed_in_the_exception(bool enabled)
    {
        const string privateDetail = "private provider detail";
        var logger = new CapturingLogger();
        var sut = Service(new Handler(HttpStatusCode.BadRequest, privateDetail),
            options: new DecisionOptions { LogProviderErrorBody = enabled }, logger: logger);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => sut.DecideAsync(Model(), Command(), default));

        Assert.Equal(HttpStatusCode.BadRequest, error.StatusCode);
        Assert.DoesNotContain(privateDetail, error.Message);
        if (enabled)
            Assert.Contains(privateDetail, Assert.Single(logger.Messages));
        else
            Assert.Empty(logger.Messages);
    }

    [Fact]
    public async Task Logged_provider_errors_are_truncated()
    {
        var logger = new CapturingLogger();
        var body = new string('x', 4096) + "not logged";
        var sut = Service(new Handler(HttpStatusCode.BadRequest, body),
            options: new DecisionOptions { LogProviderErrorBody = true }, logger: logger);

        await Assert.ThrowsAsync<HttpRequestException>(() => sut.DecideAsync(Model(), Command(), default));

        var log = Assert.Single(logger.Messages);
        Assert.Contains(new string('x', 4096), log);
        Assert.DoesNotContain("not logged", log);
        Assert.Contains("truncated: True", log);
    }

    [Fact]
    public async Task Object_state_is_serialized_as_a_string_for_the_provider()
    {
        var handler = new Handler(HttpStatusCode.OK, Answer);
        var command = Command();
        command.State = Json("""{"question":"what?","chunks":[{"text":"evidence"}]}""");
        command.Questions["is_philosophical"].Criteria = Json("""{"true":"yes","false":"no"}""");

        await Service(handler).DecideAsync(Model(), command, default);

        var sent = Json(handler.Body!);
        Assert.Equal(JsonValueKind.String, sent.GetProperty("state").ValueKind);
        Assert.Contains("evidence", sent.GetProperty("state").GetString());
        Assert.Equal("yes", sent.GetProperty("questions").GetProperty("is_philosophical")
            .GetProperty("criteria").GetProperty("true").GetString());
    }

    [Theory]
    [InlineData("\"text\"", "text")]
    [InlineData("[\"one\",\"two\"]", "[\"one\",\"two\"]")]
    [InlineData("{\"question\":\"what?\"}", "{\"question\":\"what?\"}")]
    public void The_provider_state_is_always_a_string(string stateJson, string expected)
        => Assert.Equal(expected, HttpDecisionService.ProviderState(Json(stateJson)));

    // ---------- handler and billing ----------

    private sealed class Resolver(ResolvedAiModel model) : IAiModelResolver
    {
        public Task<ResolvedAiModel> ResolveAsync(int? customerId, UsageFeature feature, CancellationToken ct) => Task.FromResult(model);
        public Task<ResolvedAiModel> GetDefaultRagModelAsync(CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Decisions(string text, long? input = 120) : IDecisionService
    {
        public int Calls { get; private set; }

        public Task<DecisionInvocation> DecideAsync(ResolvedAiModel model, DecisionRequest request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new DecisionInvocation(text, input, 0, 0));
        }
    }

    private sealed class Pricing : IPricingEngine
    {
        public Task<ChargeResult> CalculateAsync(int customerId, TokenUsageInput usage, UsageFeature feature, Guid aiModelId, CancellationToken ct)
            => Task.FromResult(new ChargeResult(0.01m, 60000m, 600m, 2m, 100m, 1200m));
    }

    private sealed class Ledger(decimal balance = 1000m) : ICreditLedgerService
    {
        public List<(string Key, UsageRecord Record)> Charges { get; } = [];

        public Task<ChargeOutcome> ChargeAsync(int customerId, ChargeResult charge, UsageRecord record, string key, CancellationToken ct)
        {
            Charges.Add((key, record));
            return Task.FromResult(ChargeOutcome.Success);
        }

        public Task<ChargeOutcome> TopUpAsync(int customerId, decimal amountToman, string reference, string? description, CancellationToken ct)
            => throw new NotSupportedException();

        public Task<decimal> GetBalanceAsync(int customerId, CancellationToken ct) => Task.FromResult(balance);
    }

    private static DecisionCommandHandler Sut(Decisions decisions, Ledger ledger, ResolvedAiModel? model = null)
        => new(decisions, new Pricing(), ledger, new Resolver(model ?? Model()), NullLogger<DecisionCommandHandler>.Instance);

    [Fact]
    public async Task A_customer_call_is_answered_and_billed()
    {
        var ledger = new Ledger();

        var response = await Sut(new Decisions(Answer), ledger).Handle(Command(), default);

        Assert.Equal(0.97, response.Answers["is_philosophical"].Noul);
        Assert.Equal("high", response.Answers["complexity"].Choice);
        Assert.NotNull(response.Price);
        var charge = Assert.Single(ledger.Charges);
        Assert.Equal(UsageFeature.DecisionMaking, charge.Record.Feature);
        Assert.Equal(120, charge.Record.InputTokens);
    }

    [Fact]
    public async Task An_admin_call_is_not_billed()
    {
        var ledger = new Ledger();

        var response = await Sut(new Decisions(Answer), ledger).Handle(Command(null), default);

        Assert.Null(response.Price);
        Assert.Empty(ledger.Charges);
    }

    [Fact]
    public async Task No_credit_or_a_wrong_model_means_no_provider_call()
    {
        var decisions = new Decisions(Answer);

        await Assert.ThrowsAsync<InsufficientCreditException>(() => Sut(decisions, new Ledger(0m)).Handle(Command(), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Sut(decisions, new Ledger(), Model(AiModelKind.Normal)).Handle(Command(), default));

        Assert.Equal(0, decisions.Calls);
    }

    [Fact]
    public async Task An_invalid_answer_still_bills_the_reported_usage()
    {
        var ledger = new Ledger();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Sut(new Decisions("{}"), ledger).Handle(Command(), default));

        Assert.Single(ledger.Charges);
    }

    [Fact]
    public async Task A_request_id_only_deduplicates_the_same_request_of_the_same_customer()
    {
        var ledger = new Ledger();
        var sut = Sut(new Decisions(Answer), ledger);
        var id = Guid.NewGuid();
        var first = Command(); first.RequestId = id;
        var retry = Command(); retry.RequestId = id;
        var changed = Command(); changed.RequestId = id; changed.State = Json("\"other\"");
        var other = Command(8); other.RequestId = id;

        foreach (var command in new[] { first, retry, changed, other })
            await sut.Handle(command, default);

        var keys = ledger.Charges.Select(c => c.Key).ToList();
        Assert.Equal(keys[0], keys[1]);
        Assert.Equal(3, keys.Distinct().Count());
        Assert.All(keys, key => Assert.True(key.Length <= 200));
    }

    // ---------- source contracts ----------

    private static string? Read(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);

        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SiloAI.slnx")))
            dir = dir.Parent;

        return dir is null ? null : File.ReadAllText(Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray()));
    }

    [Fact]
    public void The_page_is_admin_only_uses_telerik_and_is_linked_for_admins()
    {
        var page = Read("SiloAI.UI", "Pages", "DecisionMaking.razor");
        var layout = Read("SiloAI.UI", "Shared", "MainLayout.razor");

        if (page is null || layout is null) return;

        Assert.Contains("@page \"/decision-making\"", page);
        Assert.Contains("@attribute [Authorize(Policy = UiPolicies.AdminOnly)]", page);
        Assert.Contains("<TelerikGrid", page);
        Assert.Contains("<TelerikTextArea", page);
        Assert.Contains("<TelerikDropDownList", page);
        Assert.DoesNotContain("spinner-border", page);

        var link = layout.IndexOf("href=\"/decision-making\"", StringComparison.Ordinal);
        Assert.True(link > 0);
        var open = layout.LastIndexOf("<AuthorizeView", link, StringComparison.Ordinal);
        Assert.True(open > layout.LastIndexOf("</AuthorizeView>", link, StringComparison.Ordinal));
        Assert.Contains("UiPolicies.AdminOnly", layout.Substring(open, link - open));
    }

    [Fact]
    public void The_api_model_page_and_registration_are_wired()
    {
        var controller = Read("SiloAI.Api", "Controllers", "DecisionsController.cs");

        if (controller is null) return;

        Assert.Contains("[Route(\"api/decisions\")]", controller);
        Assert.Contains("JwtBearerDefaults.AuthenticationScheme", controller);
        Assert.Contains("ApiKeyAuthenticationHandler.SchemeName", controller);
        Assert.Contains("AddDecisionServices", Read("SiloAI.Api", "Program.Services.cs"));
        Assert.Contains("AiModelKind.DecisionMaking", Read("SiloAI.UI", "Pages", "AiModels.razor"));
        Assert.Contains("AiModelKind.DecisionMaking", Read("SiloAI.UI", "Pages", "AiModels.razor.cs"));
        Assert.Contains("UsageFeature.DecisionMaking",
            Read("SiloAI.Application.Api", "Features", "AiModels", "Queries", "GetModelAssignmentsQueryHandler.cs"));
        Assert.Contains("DecisionRules.ValidateAssignment",
            Read("SiloAI.Application.Api", "Features", "AiModels", "Commands", "SetModelAssignmentCommandHandler.cs"));
    }
}
