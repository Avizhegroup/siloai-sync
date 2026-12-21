using SiloAI.Application.Shared.Contracts.AiModels;

namespace SiloAI.Agent.Rag;

/// <summary>What the reranking model answered and what the call consumed (for billing).</summary>
public sealed record RerankInvocation(string Text, long InputTokens, long CachedInputTokens, long OutputTokens);

/// <summary>
/// The model call of reranking, isolated so the service around it (settings, ordering, billing,
/// fallbacks) can be tested without a model.
/// </summary>
public interface IRerankInvoker
{
    Task<RerankInvocation> InvokeAsync(
        ResolvedAiModel model, string instructions, string userMessage, CancellationToken cancellationToken);
}
