using SiloAI.Application.Shared.Contracts.AiModels;
using SiloAI.Application.Shared.Features;

namespace SiloAI.Application.Shared.Contracts.DecisionMaking;

/// <summary>Raw provider answer plus the token usage it reported (null input = usage not reported).</summary>
public sealed record DecisionInvocation(string Text, long? InputTokens, long CachedInputTokens, long OutputTokens);

/// <summary>
/// Calls a decision model. It neither resolves models nor bills; customer-facing callers send
/// <see cref="DecisionCommand"/>, which does both (see docs/Decision-Making.md).
/// </summary>
public interface IDecisionService
{
    Task<DecisionInvocation> DecideAsync(ResolvedAiModel model, DecisionRequest request, CancellationToken cancellationToken);
}
