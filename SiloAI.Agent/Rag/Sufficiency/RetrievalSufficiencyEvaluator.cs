using System.Diagnostics;
using System.Text.Json;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SiloAI.Application.Shared.Contracts.Rag;
using SiloAI.Application.Shared.Features;

namespace SiloAI.Agent.Rag;

public enum SufficiencyStatus
{
    Sufficient,
    Insufficient,
    /// <summary>The evaluation did not happen or cannot be trusted; neither yes nor no.</summary>
    Failed
}

public enum EvidenceVerdict
{
    Unknown,
    NoEvidence,
    Sufficient,
    Incomplete,
    Irrelevant,
    Conflicting
}

public sealed record SufficiencyResult(
    SufficiencyStatus Status,
    EvidenceVerdict Verdict,
    string Reason,
    string? MissingInformation = null,
    bool ConflictingInformation = false)
{
    public bool IsSufficient => Status == SufficiencyStatus.Sufficient;
}

public interface IRetrievalSufficiencyEvaluator
{
    RetrievalSufficiencyOptions Options { get; }

    /// <summary>Never throws for a model or provider problem: that is a <see cref="SufficiencyStatus.Failed"/> result.</summary>
    Task<SufficiencyResult> EvaluateAsync(
        string question, IReadOnlyList<RagSearchHit> evidence, string correlationId, CancellationToken cancellationToken);

    /// <summary>Called when a turn ends, to record whether the agent had to search again.</summary>
    void ReportTurn(string correlationId, SufficiencyStatus initial, int additionalSearches, SufficiencyStatus final)
    {
    }
}

/// <summary>
/// Asks the decision model (through <see cref="DecisionCommand"/>, so model assignment, credit and
/// billing are the existing ones) whether the chunks together can answer the question.
/// </summary>
public sealed class RetrievalSufficiencyEvaluator(
    IServiceScopeFactory scopeFactory,
    IOptions<RetrievalSufficiencyOptions> options,
    ILogger<RetrievalSufficiencyEvaluator> logger) : IRetrievalSufficiencyEvaluator
{
    private const string VerdictId = "verdict";
    private const string ConflictId = "conflict";
    private const string MissingId = "missing";
    private const int MaxEvidenceChars = 12000;

    public RetrievalSufficiencyOptions Options => options.Value;

    public async Task<SufficiencyResult> EvaluateAsync(
        string question, IReadOnlyList<RagSearchHit> evidence, string correlationId, CancellationToken cancellationToken)
    {
        var chunks = evidence
            .Where(h => !string.IsNullOrWhiteSpace(h.Content))
            .Take(Math.Max(1, Options.MaxChunks))
            .ToList();

        if (chunks.Count == 0)
        {
            logger.LogInformation("Retrieval sufficiency {CorrelationId}: no evidence, insufficient.", correlationId);

            return new(SufficiencyStatus.Insufficient, EvidenceVerdict.NoEvidence,
                "Nothing was retrieved.", "Any information about the subject of the question.");
        }

        logger.LogInformation(
            "Retrieval sufficiency {CorrelationId}: evaluating {ChunkCount} chunks.", correlationId, chunks.Count);

        var watch = Stopwatch.StartNew();

        try
        {
            var prompt = RetrievalSufficiencyPrompt.Default;
            var boundedEvidence = BuildEvidence(chunks);
            var command = new DecisionCommand
            {
                State = JsonSerializer.SerializeToElement(new
                {
                    question,
                    chunks = boundedEvidence.Select((e, i) => new { rank = i + 1, source = e.Source, text = e.Text })
                }),
                Questions = new()
                {
                    [VerdictId] = Ask(DecisionRules.Choice, prompt.Verdict),
                    [ConflictId] = Ask(DecisionRules.Noul, prompt.Conflict),
                    [MissingId] = Ask(DecisionRules.Choice, prompt.Missing)
                }
            };

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, Options.TimeoutSeconds)));

            // Its own scope: a failed billing write must not stay tracked in the chat's DbContext.
            await using var scope = scopeFactory.CreateAsyncScope();
            var response = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(command, timeout.Token);

            var result = Read(response, prompt);

            logger.LogInformation(
                "Retrieval sufficiency {CorrelationId}: {Status} ({Verdict}, conflict {Conflict}) in {DurationMs} ms; tokens in {InputTokens} out {OutputTokens}.",
                correlationId, result.Status, result.Verdict, result.ConflictingInformation, watch.ElapsedMilliseconds,
                response.TokenUsage.InputTokenCount, response.TokenUsage.OutputTokenCount);

            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            var reason = ex is OperationCanceledException ? "The evaluation timed out." : "The evaluation failed.";

            logger.LogWarning(ex, "Retrieval sufficiency {CorrelationId}: {Reason} after {DurationMs} ms.",
                correlationId, reason, watch.ElapsedMilliseconds);

            return new(SufficiencyStatus.Failed, EvidenceVerdict.Unknown, reason);
        }
    }

    public void ReportTurn(string correlationId, SufficiencyStatus initial, int additionalSearches, SufficiencyStatus final)
        => logger.LogInformation(
            "Retrieval sufficiency {CorrelationId}: turn ended; initial {Initial}, additional searches {Searches}, last evaluation {Final}.",
            correlationId, initial, additionalSearches, final);

    private List<(string Source, string Text)> BuildEvidence(List<RagSearchHit> chunks)
    {
        var remaining = MaxEvidenceChars;
        var perChunk = Math.Max(1, Options.RerankMaxPassageChars);
        var evidence = new List<(string Source, string Text)>();

        foreach (var chunk in chunks)
        {
            if (remaining <= 0)
                break;

            evidence.Add((chunk.FileName, Truncate(chunk.Content, Math.Min(perChunk, remaining))));
            remaining -= evidence[^1].Text.Length;
        }

        return evidence;
    }

    private static string Truncate(string text, int maxChars)
        => text.Length <= maxChars
            ? text
            : text[..Math.Max(1, maxChars - 1)] + "…";

    private static DecisionQuestionDto Ask(string type, RetrievalSufficiencyPrompt.Question question) => new()
    {
        Type = type,
        Instructions = JsonSerializer.SerializeToElement(question.Instructions),
        Criteria = JsonSerializer.SerializeToElement(question.Criteria)
    };

    private static SufficiencyResult Read(DecisionResponse response, RetrievalSufficiencyPrompt prompt)
    {
        var answers = response.Answers;
        var verdict = answers.GetValueOrDefault(VerdictId)?.Choice switch
        {
            "sufficient" => EvidenceVerdict.Sufficient,
            "incomplete" => EvidenceVerdict.Incomplete,
            "irrelevant" => EvidenceVerdict.Irrelevant,
            "conflicting" => EvidenceVerdict.Conflicting,
            _ => EvidenceVerdict.Unknown
        };

        // A refused or missing verdict is not an answer either way.
        if (verdict == EvidenceVerdict.Unknown)
            return new(SufficiencyStatus.Failed, verdict, "The decision model gave no verdict.");

        var conflict = verdict == EvidenceVerdict.Conflicting || answers.GetValueOrDefault(ConflictId)?.Noul >= 0.5;

        if (conflict)
            verdict = EvidenceVerdict.Conflicting;

        var sufficient = verdict == EvidenceVerdict.Sufficient;
        var missingKey = answers.GetValueOrDefault(MissingId)?.Choice;
        var missing = sufficient || missingKey is null or "none"
            ? null
            : prompt.Missing.Criteria.GetValueOrDefault(missingKey);

        return new(
            sufficient ? SufficiencyStatus.Sufficient : SufficiencyStatus.Insufficient,
            verdict,
            prompt.Verdict.Criteria[verdict.ToString().ToLowerInvariant()],
            missing,
            conflict);
    }
}
