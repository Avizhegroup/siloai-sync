using System.Reflection;
using System.Text.Json;
using MediatR;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SiloAI.Agent.Rag;
using SiloAI.Application.Shared.Contracts.Rag;
using SiloAI.Application.Shared.Features;
using Xunit;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

namespace SiloAI.Tests;

/// <summary>
/// The decision model is mocked: these tests cover what is sent to it and how its answers (and failures)
/// are turned into behaviour, not the model's own judgement.
/// </summary>
public class RetrievalSufficiencyTests
{
    /// <summary>Stands in for IMediator and IChatClient without depending on all of their members.</summary>
    public class Proxy : DispatchProxy
    {
        public Func<MethodInfo, object?[], object?> Handler = default!;
        protected override object? Invoke(MethodInfo? method, object?[]? args) => Handler(method!, args ?? []);

        public static T For<T>(Func<MethodInfo, object?[], object?> handler) where T : class
        {
            var proxy = Create<T, Proxy>();
            ((Proxy)(object)proxy).Handler = handler;
            return proxy;
        }
    }

    private static RagSearchHit Hit(string content, double? score = 0.8)
        => new(Guid.NewGuid(), Guid.NewGuid(), "doc.md", null, 0, content, 0.2, 0.8, score);

    private static DecisionResponse Answer(string verdict, double conflict = 0, string missing = "none") => new()
    {
        Answers = new()
        {
            ["verdict"] = new() { Type = "choice", Choice = verdict },
            ["conflict"] = new() { Type = "noul", Noul = conflict },
            ["missing"] = new() { Type = "choice", Choice = missing }
        }
    };

    private static RetrievalSufficiencyEvaluator Evaluator(
        Func<DecisionCommand, CancellationToken, Task<DecisionResponse>> decide, RetrievalSufficiencyOptions? options = null)
    {
        var mediator = Proxy.For<IMediator>((_, args) => decide((DecisionCommand)args[0]!, (CancellationToken)args[1]!));
        var provider = new ServiceCollection().AddSingleton(mediator).BuildServiceProvider();

        return new(provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(options ?? new RetrievalSufficiencyOptions { Enabled = true }),
            NullLogger<RetrievalSufficiencyEvaluator>.Instance);
    }

    private static Task<SufficiencyResult> Evaluate(DecisionResponse response, params RagSearchHit[] hits)
        => Evaluator((_, _) => Task.FromResult(response)).EvaluateAsync("question", hits, "test", default);

    [Fact]
    public async Task One_chunk_or_several_together_can_be_sufficient()
    {
        Assert.True((await Evaluate(Answer("sufficient"), Hit("the answer"))).IsSufficient);
        Assert.True((await Evaluate(Answer("sufficient"), Hit("part one"), Hit("part two"))).IsSufficient);
    }

    [Theory]
    [InlineData("incomplete", EvidenceVerdict.Incomplete)]
    [InlineData("irrelevant", EvidenceVerdict.Irrelevant)]
    [InlineData("conflicting", EvidenceVerdict.Conflicting)]
    public async Task Other_verdicts_are_insufficient_even_with_high_scores(string verdict, EvidenceVerdict expected)
    {
        var result = await Evaluate(Answer(verdict, missing: "specific_fact"), Hit("related", 0.99));

        Assert.Equal(SufficiencyStatus.Insufficient, result.Status);
        Assert.Equal(expected, result.Verdict);
        Assert.NotNull(result.MissingInformation);
    }

    [Fact]
    public async Task A_contradiction_overrides_a_sufficient_verdict()
    {
        var result = await Evaluate(Answer("sufficient", conflict: 0.9), Hit("yes"), Hit("no"));

        Assert.False(result.IsSufficient);
        Assert.True(result.ConflictingInformation);
    }

    [Fact]
    public async Task No_usable_chunks_is_insufficient_without_calling_the_model()
    {
        var sut = Evaluator((_, _) => throw new InvalidOperationException("must not be called"));

        Assert.Equal(EvidenceVerdict.NoEvidence, (await sut.EvaluateAsync("q", [], "t", default)).Verdict);
        Assert.Equal(SufficiencyStatus.Insufficient, (await sut.EvaluateAsync("q", [Hit("  ")], "t", default)).Status);
    }

    [Fact]
    public async Task The_request_is_bounded_and_carries_the_question_and_evidence()
    {
        DecisionCommand? sent = null;
        var sut = Evaluator((command, _) => { sent = command; return Task.FromResult(Answer("sufficient")); },
            new() { Enabled = true, MaxChunks = 2 });

        await sut.EvaluateAsync("how much?", [Hit("a", 0.05), Hit("b"), Hit("c")], "t", default);

        Assert.Equal("how much?", sent!.State.GetProperty("question").GetString());
        Assert.Equal(2, sent.State.GetProperty("chunks").GetArrayLength());
        Assert.Equal("a", sent.State.GetProperty("chunks")[0].GetProperty("text").GetString());
        Assert.Null(DecisionRules.Validate(sent));
    }

    [Fact]
    public async Task Evaluation_evidence_is_bounded_per_chunk_and_in_total()
    {
        DecisionCommand? sent = null;
        var sut = Evaluator((command, _) => { sent = command; return Task.FromResult(Answer("sufficient")); },
            new() { Enabled = true, MaxChunks = 30, RerankMaxPassageChars = 1000 });

        var hits = Enumerable.Range(1, 30).Select(i => Hit(new string((char)('a' + i % 26), 5000), 0.9)).ToArray();
        await sut.EvaluateAsync("how much?", hits, "t", default);

        var chunks = sent!.State.GetProperty("chunks");
        Assert.True(chunks.GetArrayLength() <= 30);
        Assert.All(chunks.EnumerateArray(), chunk =>
            Assert.True(chunk.GetProperty("text").GetString()!.Length <= 1000));

        var evidenceChars = chunks.EnumerateArray()
            .Sum(chunk => chunk.GetProperty("text").GetString()!.Length);
        Assert.True(evidenceChars <= 12000);
    }

    [Fact]
    public async Task Provider_errors_timeouts_and_bad_output_are_failures_not_verdicts()
    {
        var apiError = Evaluator((_, _) => throw new HttpRequestException("down"));
        var malformed = Evaluator((_, _) => throw new InvalidOperationException("invalid response"));
        var noVerdict = Evaluator((_, _) => Task.FromResult(new DecisionResponse()));
        var slow = Evaluator(async (_, ct) => { await Task.Delay(TimeSpan.FromSeconds(30), ct); return Answer("sufficient"); },
            new() { Enabled = true, TimeoutSeconds = 1 });

        foreach (var sut in new[] { apiError, malformed, noVerdict, slow })
            Assert.Equal(SufficiencyStatus.Failed, (await sut.EvaluateAsync("q", [Hit("x")], "t", default)).Status);
    }

    [Fact]
    public void Candidates_below_the_rerank_cut_off_are_kept_for_evaluation()
    {
        var pool = new[] { "high", "low" };
        RerankedItem[] reranked = [new(0, 0.9), new(1, 0.1)];

        Assert.Equal(2, RagSearchService.RankedCandidates<string>(pool, reranked).Count);
        Assert.Single(RagSearchService.SelectRerankedCandidates<string>(pool, reranked));
    }

    [Fact]
    public async Task Additional_searches_are_evaluated_together_with_the_first_evidence()
    {
        var sizes = new List<int>();
        var sut = Evaluator((command, _) =>
        {
            sizes.Add(command.State.GetProperty("chunks").GetArrayLength());
            return Task.FromResult(Answer("sufficient"));
        });
        var first = new SufficiencyResult(SufficiencyStatus.Insufficient, EvidenceVerdict.Incomplete, "r", "a price");

        using var turn = RetrievalEvidenceTurn.Begin(sut, "q", "t", [Hit("one")], first);
        Assert.Contains("a price", turn.Note!);

        turn.Add([Hit("two")]);
        turn.Add([Hit("three")]);
        await turn.RefreshAsync(default);
        await turn.RefreshAsync(default);

        Assert.Equal(new[] { 3 }, sizes);
        Assert.Null(turn.Note);
    }

    [Fact]
    public async Task Evaluations_per_turn_are_capped_and_a_stale_note_is_dropped()
    {
        var calls = 0;
        var sut = Evaluator((_, _) => { calls++; return Task.FromResult(Answer("incomplete")); },
            new() { Enabled = true, MaxEvaluationsPerTurn = 2 });
        var first = new SufficiencyResult(SufficiencyStatus.Insufficient, EvidenceVerdict.Incomplete, "r");

        using var turn = RetrievalEvidenceTurn.Begin(sut, "q", "t", [Hit("one")], first);

        for (var i = 0; i < 4; i++)
        {
            turn.Add([Hit($"more {i}")]);
            await turn.RefreshAsync(default);
        }

        Assert.Equal(1, calls);
        Assert.Null(turn.Note);
    }

    [Theory]
    [InlineData(SufficiencyFailurePolicy.Continue, false)]
    [InlineData(SufficiencyFailurePolicy.Cautious, true)]
    public void The_failure_policy_decides_what_the_agent_is_told(SufficiencyFailurePolicy policy, bool hasNote)
    {
        var sut = Evaluator((_, _) => Task.FromResult(Answer("sufficient")), new() { Enabled = true, FailurePolicy = policy });
        var failed = new SufficiencyResult(SufficiencyStatus.Failed, EvidenceVerdict.Unknown, "r");

        using var turn = RetrievalEvidenceTurn.Begin(sut, "q", "t", [], failed);

        Assert.Equal(hasNote, turn.Note is not null);
    }

    [Fact]
    public async Task The_note_is_added_only_while_a_turn_is_active()
    {
        List<ChatMessage> seen = [];
        var inner = Proxy.For<IChatClient>((method, args) =>
        {
            if (method.Name != nameof(IChatClient.GetResponseAsync)) return null;
            seen = [.. (IEnumerable<ChatMessage>)args[0]!];
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok")));
        });
        var client = new RetrievalSufficiencyChatClient(inner);
        List<ChatMessage> messages = [new(ChatRole.User, "q")];
        var insufficient = new SufficiencyResult(SufficiencyStatus.Insufficient, EvidenceVerdict.Incomplete, "r");

        using (RetrievalEvidenceTurn.Begin(Evaluator((_, _) => Task.FromResult(Answer("sufficient"))), "q", "t", [], insufficient))
        {
            await client.GetResponseAsync(messages);
            Assert.Equal(2, seen.Count);
        }

        await client.GetResponseAsync(messages);
        Assert.Single(seen);
        Assert.Single(messages);
    }

    [Fact]
    public void The_feature_is_off_by_default()
    {
        var options = new RetrievalSufficiencyOptions();

        Assert.False(options.Enabled);
        Assert.Equal(SufficiencyFailurePolicy.Continue, options.FailurePolicy);
    }
}
