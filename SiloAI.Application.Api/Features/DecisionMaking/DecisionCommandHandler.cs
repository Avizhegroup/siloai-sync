using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SiloAI.Application.Api.Services;
using SiloAI.Application.Shared.Contracts.DecisionMaking;

namespace SiloAI.Application.Api.Features;

/// <summary>Validates, checks credit, calls the assigned decision model and bills the customer.</summary>
public class DecisionCommandHandler(
    IDecisionService decisionService,
    IPricingEngine pricingEngine,
    ICreditLedgerService ledgerService,
    IAiModelResolver modelResolver,
    ILogger<DecisionCommandHandler> logger) : IRequestHandler<DecisionCommand, DecisionResponse>
{
    public async Task<DecisionResponse> Handle(DecisionCommand request, CancellationToken cancellationToken)
    {
        var problem = DecisionRules.Validate(request);

        if (problem is not null)
            throw new BadRequestException(problem);

        await ledgerService.EnsureCreditAsync(request.CustomerId, cancellationToken);

        var model = await modelResolver.ResolveAsync(request.CustomerId, UsageFeature.DecisionMaking, cancellationToken);

        if (model.Kind != AiModelKind.DecisionMaking)
            throw new InvalidOperationException($"Model '{model.Identifier}' is not a decision-making model.");

        var result = await decisionService.DecideAsync(model, request, cancellationToken);

        RequestPriceDto? price = null;

        // The provider has been paid for at this point, so bill before looking at the answers.
        if (request.CustomerId is { } customerId)
        {
            if (result.InputTokens is null)
                logger.LogError(
                    "Decision model '{Model}' returned no token usage for customer {CustomerId}; the call could not be billed.",
                    model.Identifier, customerId);
            else
                // Not cancellable: a caller's timeout must not leave a paid provider call unbilled.
                price = await BillAsync(customerId, request, model, result, CancellationToken.None);
        }

        var answers = DecisionRules.ParseAnswers(result.Text, request.Questions)
            ?? throw new InvalidOperationException("The decision model returned an invalid or incomplete response.");

        var input = result.InputTokens ?? 0;

        return new DecisionResponse
        {
            Model = model.Identifier,
            Answers = answers,
            TokenUsage = new ChatTokenUsageDto
            {
                InputTokenCount = input,
                CachedInputTokenCount = result.CachedInputTokens,
                OutputTokenCount = result.OutputTokens,
                TotalTokenCount = input + result.OutputTokens
            },
            Price = price
        };
    }

    private async Task<RequestPriceDto> BillAsync(
        int customerId, DecisionCommand request, ResolvedAiModel model, DecisionInvocation usage,
        CancellationToken cancellationToken)
    {
        var charge = await pricingEngine.CalculateAsync(
            customerId,
            new TokenUsageInput(usage.InputTokens!.Value, usage.CachedInputTokens, usage.OutputTokens),
            UsageFeature.DecisionMaking, model.AiModelId, cancellationToken);

        var record = new UsageRecord
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            Feature = UsageFeature.DecisionMaking,
            Model = model.Identifier,
            InputTokens = CreditGuard.ToInt(usage.InputTokens!.Value),
            CachedTokens = CreditGuard.ToInt(usage.CachedInputTokens),
            OutputTokens = CreditGuard.ToInt(usage.OutputTokens),
            CostUsd = charge.CostUsd,
            FxRateUsed = charge.FxRateUsed,
            MultiplierUsed = charge.MultiplierUsed,
            FloorTomanUsed = charge.FloorTomanUsed,
            ChargeToman = charge.ChargeToman,
            ConversationId = null,
            CreatedAt = DateTime.Now
        };

        var outcome = await ledgerService.ChargeAsync(
            customerId, charge, record, IdempotencyKey(customerId, request), cancellationToken);

        if (outcome == ChargeOutcome.InsufficientBalance)
            throw new InsufficientCreditException();

        return RequestPriceDto.From(charge);
    }

    /// <summary>
    /// A RequestId protects a retry of the same request only: the customer and a hash of the content are
    /// part of the key, so reusing an id for other content (or by another customer) is still charged.
    /// </summary>
    internal static string IdempotencyKey(int customerId, DecisionCommand request)
    {
        if (request.RequestId is not { } requestId)
            return $"decision:{Guid.NewGuid():N}";

        var content = JsonSerializer.Serialize(new { request.State, request.Questions });
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)))[..32];

        return $"decision:{customerId}:{requestId:N}:{hash}";
    }
}
