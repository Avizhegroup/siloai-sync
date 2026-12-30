namespace SiloAI.Agent.Rag;

public enum SufficiencyFailurePolicy
{
    /// <summary>Continue with normal search hits and no sufficiency note.</summary>
    Continue = 0,

    /// <summary>Same evidence, plus a note telling the agent that sufficiency was not verified.</summary>
    Cautious = 1
}

/// <summary>"RAG:RetrievalSufficiency". Controls reranking and RAG chat evidence evaluation.</summary>
public class RetrievalSufficiencyOptions
{
    public const string SectionName = "RAG:RetrievalSufficiency";

    public bool Enabled { get; set; }

    public int RerankCandidates { get; set; } = 30;

    public int RerankMaxPassageChars { get; set; } = 1000;

    public string? RerankEndpoint { get; set; }

    public string? RerankApiKey { get; set; }

    /// <summary>Most chunks sent to the decision model (and shown to the agent) per evaluation.</summary>
    public int MaxChunks { get; set; } = 20;

    public int TimeoutSeconds { get; set; } = 15;

    /// <summary>Most decision-model calls in one chat turn, the initial one included.</summary>
    public int MaxEvaluationsPerTurn { get; set; } = 3;
    public bool UseDecision { get; set; }

    public SufficiencyFailurePolicy FailurePolicy { get; set; } = SufficiencyFailurePolicy.Continue;
}
