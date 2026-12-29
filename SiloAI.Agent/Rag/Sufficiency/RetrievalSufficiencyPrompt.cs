using System.Text.Json;

namespace SiloAI.Agent.Rag;

/// <summary>The evaluation wording, kept in Contents/Instructions/Decision/retrieval-sufficiency.json.</summary>
public sealed class RetrievalSufficiencyPrompt
{
    public const string ResourceName = "retrieval-sufficiency.json";

    public sealed class Question
    {
        public string Instructions { get; set; } = string.Empty;
        public Dictionary<string, string> Criteria { get; set; } = [];
    }

    public Question Verdict { get; set; } = new();
    public Question Conflict { get; set; } = new();
    public Question Missing { get; set; } = new();
    public string InsufficientNote { get; set; } = string.Empty;
    public string ConflictNote { get; set; } = string.Empty;
    public string CautiousNote { get; set; } = string.Empty;

    private static readonly Lazy<RetrievalSufficiencyPrompt> Embedded = new(() =>
    {
        using var stream = typeof(RetrievalSufficiencyPrompt).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded prompt '{ResourceName}' is missing.");

        return JsonSerializer.Deserialize<RetrievalSufficiencyPrompt>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    });

    public static RetrievalSufficiencyPrompt Default => Embedded.Value;
}
