using Microsoft.Extensions.AI;
using SiloAI.Application.Shared.Contracts.Rag;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

namespace SiloAI.Agent.Rag;

/// <summary>
/// The evidence of one chat turn: what retrieval found up front plus what the agent's own searches add.
/// Scoped to the current async flow, like TurnMessageSubstitution, because agents are cached and shared.
/// New evidence is re-evaluated once before the next model call (not per chunk or per tool call), and at
/// most MaxEvaluationsPerTurn times per turn.
/// </summary>
public sealed class RetrievalEvidenceTurn : IDisposable
{
    private static readonly AsyncLocal<RetrievalEvidenceTurn?> Flow = new();

    public static RetrievalEvidenceTurn? Current => Flow.Value;

    private readonly IRetrievalSufficiencyEvaluator evaluator;
    private readonly string question;
    private readonly string correlationId;
    private readonly List<IReadOnlyList<RagSearchHit>> batches;
    private readonly RetrievalEvidenceTurn? previous;
    private readonly SufficiencyStatus initialStatus;
    private bool pending;

    private RetrievalEvidenceTurn(
        IRetrievalSufficiencyEvaluator evaluator, string question, string correlationId,
        IReadOnlyList<RagSearchHit> initial, SufficiencyResult result)
    {
        this.evaluator = evaluator;
        this.question = question;
        this.correlationId = correlationId;
        batches = [initial];
        initialStatus = result.Status;
        LastResult = result;
        Note = NoteFor(result);
        previous = Flow.Value;
    }

    /// <summary>Starts the turn for the current async flow; dispose to end it.</summary>
    public static RetrievalEvidenceTurn Begin(
        IRetrievalSufficiencyEvaluator evaluator, string question, string correlationId,
        IReadOnlyList<RagSearchHit> initial, SufficiencyResult result)
    {
        var turn = new RetrievalEvidenceTurn(evaluator, question, correlationId, initial, result);
        Flow.Value = turn;
        return turn;
    }

    public SufficiencyResult LastResult { get; private set; }

    /// <summary>What the agent is told about the latest evaluation; null when there is nothing to say.</summary>
    public string? Note { get; private set; }

    public int Evaluations { get; private set; } = 1;

    public int AdditionalSearches => batches.Count - 1;

    public void Add(IReadOnlyList<RagSearchHit> hits)
    {
        lock (batches)
        {
            batches.Add(hits);
            pending = true;
        }
    }

    /// <summary>
    /// All evidence without duplicates, bounded: the best of every search first, newest search first, so
    /// a follow-up search cannot be crowded out by the initial results.
    /// </summary>
    public IReadOnlyList<RagSearchHit> Accumulated()
    {
        lock (batches)
        {
            var newestFirst = batches.AsEnumerable().Reverse().ToList();

            return Enumerable.Range(0, newestFirst.Max(b => b.Count))
                .SelectMany(rank => newestFirst.Where(b => rank < b.Count).Select(b => b[rank]))
                .DistinctBy(h => h.ChunkId)
                .Take(Math.Max(1, evaluator.Options.MaxChunks))
                .ToList();
        }
    }

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        if (!pending) return;

        pending = false;

        if (Evaluations >= evaluator.Options.MaxEvaluationsPerTurn)
        {
            // The old verdict does not cover the new evidence, so say nothing rather than something stale.
            Note = null;
            return;
        }

        Evaluations++;
        LastResult = await evaluator.EvaluateAsync(question, Accumulated(), correlationId, cancellationToken);
        Note = NoteFor(LastResult);
    }

    private string? NoteFor(SufficiencyResult result)
    {
        var prompt = RetrievalSufficiencyPrompt.Default;

        return result.Status switch
        {
            SufficiencyStatus.Insufficient => prompt.InsufficientNote
                .Replace("{MISSING}", result.MissingInformation ?? "not identified.")
                .Replace("{CONFLICT}", result.ConflictingInformation ? prompt.ConflictNote : string.Empty),
            SufficiencyStatus.Failed when evaluator.Options.FailurePolicy == SufficiencyFailurePolicy.Cautious
                => prompt.CautiousNote,
            _ => null
        };
    }

    public void Dispose()
    {
        Flow.Value = previous;
        evaluator.ReportTurn(correlationId, initialStatus, AdditionalSearches, LastResult.Status);
    }
}

/// <summary>Adds the current verdict to each model call of a turn; it is never saved in the conversation.</summary>
public sealed class RetrievalSufficiencyChatClient(IChatClient innerClient) : DelegatingChatClient(innerClient)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        => await base.GetResponseAsync(await WithNoteAsync(messages, cancellationToken), options, cancellationToken);

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var withNote = await WithNoteAsync(messages, cancellationToken);

        await foreach (var update in base.GetStreamingResponseAsync(withNote, options, cancellationToken))
            yield return update;
    }

    private static async Task<IEnumerable<ChatMessage>> WithNoteAsync(
        IEnumerable<ChatMessage> messages, CancellationToken cancellationToken)
    {
        if (RetrievalEvidenceTurn.Current is not { } turn)
            return messages;

        await turn.RefreshAsync(cancellationToken);

        return turn.Note is null ? messages : [.. messages, new ChatMessage(ChatRole.System, turn.Note)];
    }
}
