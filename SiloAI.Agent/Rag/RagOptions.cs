namespace SiloAI.Agent.Rag;

/// <summary>
/// Strongly-typed configuration for the RAG knowledge base feature, bound from the
/// "RAG" section of <c>appsettings.json</c>.
/// </summary>
public class RagOptions
{
    public const string SectionName = "RAG";

    /// <summary>Target chunk size in tokens.</summary>
    public int ChunkSize { get; set; } = 800;

    /// <summary>Token overlap between adjacent chunks.</summary>
    public int ChunkOverlap { get; set; } = 100;

    /// <summary>Maximum allowed upload file size in bytes.</summary>
    public long MaxFileSize { get; set; } = 25 * 1024 * 1024;

    /// <summary>File extensions that the indexer is allowed to ingest (lower-case, includes dot).</summary>
    public string[] SupportedExtensions { get; set; } = [".txt", ".md"];

    /// <summary>
    /// Weight given to keyword overlap (0–1) when blending with semantic similarity to rank
    /// search results. The remainder (1 - this) is the weight given to semantic similarity.
    /// Keyword matching helps recall exact terms (codes, names) that embeddings alone can miss.
    /// </summary>
    public double HybridKeywordWeight { get; set; } = 0.25;

    /// <summary>
    /// How many candidates to retrieve from the vector store per requested result, before
    /// blending and re-ranking down to the requested topK. A wider candidate pool gives the
    /// keyword signal more to work with; this is the standard retrieve-then-rerank pattern.
    /// </summary>
    public int HybridCandidateMultiplier { get; set; } = 4;

    /// <summary>
    /// Master switch of model-based reranking. Reranking still needs a model of the "Reranking" kind assigned
    /// to the "Reranking" feature on the AI Models page; without one search keeps its normal order.
    /// </summary>
    public bool RerankEnabled { get; set; } = true;

    /// <summary>
    /// How many of the best (vector + keyword) candidates are sent to the reranking model (never fewer
    /// than the requested topK). More candidates can increase provider usage and cost.
    /// </summary>
    public int RerankCandidates { get; set; } = 30;

    /// <summary>Longest passage sent to the reranking model (characters); longer passages are cut.</summary>
    public int RerankMaxPassageChars { get; set; } = 1000;

    /// <summary>Full HTTPS rerank URL; when omitted, OpenAI:Endpoint plus /rerank is used.</summary>
    public string? RerankEndpoint { get; set; }

    /// <summary>Optional provider key override; configure through secrets or environment variables.</summary>
    public string? RerankApiKey { get; set; }
}

/// <summary>
/// Strongly-typed OpenAI configuration — provider credentials/endpoint only. Which model to use
/// for a given call (chat, RAG, OCR, embeddings) is no longer configured here: it is resolved
/// per customer/feature from the database via IAiModelResolver (see tbl_AiModels /
/// tbl_CustomerModelAssignments), so different customers and different tasks can use different
/// models with their own pricing.
/// </summary>
public class OpenAIOptions
{
    public const string SectionName = "OpenAI";

    public string? ApiKey { get; set; }

    /// <summary>Optional custom endpoint (e.g. Azure OpenAI, GitHub Models gateway).</summary>
    public string? Endpoint { get; set; }
}
