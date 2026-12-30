namespace SiloAI.Agent.DecisionMaking;

/// <summary>Optional "DecisionMaking" configuration; empty values fall back to the OpenAI section.</summary>
public class DecisionOptions
{
    public const string SectionName = "DecisionMaking";

    /// <summary>Base URL of the provider; "/decisions" is appended.</summary>
    public string? Endpoint { get; set; }

    public string? ApiKey { get; set; }

    public int TimeoutSeconds { get; set; } = 60;
}
