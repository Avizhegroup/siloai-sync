namespace SiloAI.Application.Shared.Contracts.Rag;

public record RagSearchHit(
    Guid ChunkId,
    Guid DocumentId,
    string FileName,
    string? Category,
    int ChunkIndex,
    string Content,
    double Distance,
    double Similarity,
    double? RerankScore = null);

/// <param name="Hits">What <see cref="IRagSearchService.SearchAsync"/> returns (rerank cut-off applied).</param>
/// <param name="Candidates">The bounded, ranked set before the rerank score cut-off.</param>
public record RagSearchResult(IReadOnlyList<RagSearchHit> Hits, IReadOnlyList<RagSearchHit> Candidates);

/// <summary>
/// Semantic retrieval over the RAG knowledge base. The implementation embeds the user
/// query and ranks chunks by SQL Server 2025 <c>VECTOR_DISTANCE('cosine', …)</c>.
/// </summary>
public interface IRagSearchService
{
    /// <summary>
    /// Searches for the top-K semantically similar chunks.
    /// </summary>
    /// <param name="query">The user query to embed and search.</param>
    /// <param name="topK">Maximum number of results to return.</param>
    /// <param name="docType">When specified, restricts results to documents with this type.</param>
    /// <param name="key">When specified (and non-empty), restricts results to documents with this key.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="rerank">
    /// null = rerank when a reranking model is assigned (the default); false = never; true = same as null
    /// (reranking still needs an assigned model). See <see cref="IRagRerankService"/>.
    /// </param>
    Task<IReadOnlyList<RagSearchHit>> SearchAsync(
        string query,
        int topK,
        RagDocType? docType,
        string? key,
        CancellationToken cancellationToken,
        bool? rerank = null);

    /// <summary>
    /// <see cref="SearchAsync"/> plus the candidates before the rerank cut-off, for retrieval sufficiency
    /// evaluation. Implementations without a cut-off return the hits as candidates.
    /// </summary>
    async Task<RagSearchResult> SearchWithCandidatesAsync(
        string query, int topK, RagDocType? docType, string? key, CancellationToken cancellationToken)
    {
        var hits = await SearchAsync(query, topK, docType, key, cancellationToken);
        return new(hits, hits);
    }
}
