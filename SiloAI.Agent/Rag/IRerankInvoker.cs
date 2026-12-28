using SiloAI.Application.Shared.Contracts.AiModels;

namespace SiloAI.Agent.Rag;

/// <summary>Provider response and reported token usage; null input tokens means usage was not reported.</summary>
public sealed record RerankInvocation(string Text, long? InputTokens, long CachedInputTokens, long OutputTokens);

/// <summary>The native rerank request, isolated for testing and provider integration.</summary>
public interface IRerankInvoker
{
    Task<RerankInvocation> InvokeAsync(
        ResolvedAiModel model, string query, IReadOnlyList<string> documents, int topK, CancellationToken cancellationToken);
}
