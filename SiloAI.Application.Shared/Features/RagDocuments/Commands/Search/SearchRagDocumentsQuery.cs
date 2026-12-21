namespace SiloAI.Application.Shared.Features;

public class SearchRagDocumentsQuery : IRequest<List<RagSearchHitDto>>
{
    public string Query { get; set; }
    public int TopK { get; set; } = 10;
    public RagDocType? DocType { get; set; }
    public string? Key { get; set; }

    /// <summary>
    /// false = skip the reranking model for this search (faster and free). null/true = rerank when the
    /// platform has a reranking model assigned. See docs/Reranking.md.
    /// </summary>
    public bool? Rerank { get; set; } = true;
}
