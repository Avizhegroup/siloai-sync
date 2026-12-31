using SiloAI.Application.Shared.Features;

namespace SiloAI.Application.Shared.Contracts.RetrievalGate;

public record RetrievalGateInput(int? WorkspaceId, int? CustomerId, Guid? ConversationId, string Message, string? PreviousExchange);

public record RetrievalGateResult(bool Search, RequestPriceDto? Price)
{
    public static readonly RetrievalGateResult SearchFree = new(true, null);
}

/// <summary>Decides whether a chat turn needs the knowledge base.</summary>
public interface IRagRetrievalGate
{
    Task<RetrievalGateResult> EvaluateAsync(RetrievalGateInput input, CancellationToken cancellationToken);
}
