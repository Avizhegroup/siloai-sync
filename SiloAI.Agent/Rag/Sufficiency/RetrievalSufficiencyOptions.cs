namespace SiloAI.Agent.Rag;

public enum SufficiencyFailurePolicy
{
    /// <summary>Behave exactly as with the feature off.</summary>
    Continue = 0,

    /// <summary>Same evidence, plus a note telling the agent that sufficiency was not verified.</summary>
    Cautious = 1
}

/// <summary>"RAG:RetrievalSufficiency". The model is the one assigned to the decision-making feature.</summary>
public class RetrievalSufficiencyOptions
{
    public const string SectionName = "RAG:RetrievalSufficiency";

    public bool Enabled { get; set; }

    /// <summary>Most chunks sent to the decision model (and shown to the agent) per evaluation.</summary>
    public int MaxChunks { get; set; } = 20;

    public int TimeoutSeconds { get; set; } = 15;

    /// <summary>Most decision-model calls in one chat turn, the initial one included.</summary>
    public int MaxEvaluationsPerTurn { get; set; } = 3;

    public SufficiencyFailurePolicy FailurePolicy { get; set; } = SufficiencyFailurePolicy.Continue;
}
