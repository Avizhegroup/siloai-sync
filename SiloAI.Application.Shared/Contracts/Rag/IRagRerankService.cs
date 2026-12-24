namespace SiloAI.Application.Shared.Contracts.Rag;

/// <summary>One passage after reranking: its zero-based index and provider relevance score (0–1).</summary>
public sealed record RerankedItem(int Index, double Score);

/// <summary>
/// Reorders the passages found by the vector search by how well they answer the question, using the
/// reranking model assigned to <see cref="UsageFeature.Reranking"/> (see docs/Reranking.md). It is an
/// OPTIONAL refinement of RAG search: it returns <c>null</c> — and the caller keeps its own order — when
/// reranking is switched off, no model is assigned, the customer cannot pay, or the model call fails.
/// The service bills reported token usage; unsupported or missing billing units are logged for reconciliation.
/// </summary>
public interface IRagRerankService
{
    /// <param name="query">The user's question.</param>
    /// <param name="passages">The candidate passages, best-first by the vector/keyword ranking.</param>
    /// <param name="topK">How many to keep.</param>
    /// <returns>
    /// At most <paramref name="topK"/> items, best first; each <see cref="RerankedItem.Index"/> points into
    /// <paramref name="passages"/>. Null = no reranking happened.
    /// </returns>
    Task<IReadOnlyList<RerankedItem>?> RerankAsync(
        string query,
        IReadOnlyList<string> passages,
        int topK,
        CancellationToken cancellationToken);
}
