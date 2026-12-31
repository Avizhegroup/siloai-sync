using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SiloAI.Application.Shared.Contracts.RetrievalGate;

namespace SiloAI.Application.Api.Services;

/// <summary>
/// Asks the decision model whether retrieval is needed. Fails open: any problem means "search".
/// Runs in its own DI scope, so a failed charge or log never leaves changes in the chat's DbContext.
/// </summary>
public class RagRetrievalGate(IServiceScopeFactory scopes, ILogger<RagRetrievalGate> logger) : IRagRetrievalGate
{
    public async Task<RetrievalGateResult> EvaluateAsync(RetrievalGateInput input, CancellationToken cancellationToken)
    {
        RagRetrievalGateSetting? setting;

        try
        {
            using var settingScope = scopes.CreateScope();
            var db = settingScope.ServiceProvider.GetRequiredService<AiApiContext>();

            // The workspace's own row (even a disabled one) replaces the default.
            setting = await db.RagRetrievalGateSettings.AsNoTracking()
                .Where(s => s.WorkspaceId == null || s.WorkspaceId == input.WorkspaceId)
                .OrderByDescending(s => s.WorkspaceId != null)
                .FirstOrDefaultAsync(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Retrieval gate settings could not be read; searching.");
            return RetrievalGateResult.SearchFree;
        }

        if (setting is not { IsEnabled: true })
            return RetrievalGateResult.SearchFree;

        var watch = Stopwatch.StartNew();
        double? score = null;
        RequestPriceDto? price = null;

        try
        {
            using var callScope = scopes.CreateScope();
            var mediator = callScope.ServiceProvider.GetRequiredService<IMediator>();

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(RetrievalGateRules.TimeoutSeconds));

            var response = await mediator.Send(
                RetrievalGateRules.BuildCommand(input.CustomerId, input.Message, input.PreviousExchange, setting.KnowledgeScope),
                timeout.Token);

            price = response.Price;

            if (response.Answers.TryGetValue(RetrievalGateRules.QuestionId, out var answer))
                score = answer.Noul;
        }
        catch (Exception ex) when (ex is not InsufficientCreditException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Retrieval gate failed for customer {CustomerId}; searching.", input.CustomerId);
        }

        var skip = RetrievalGateRules.ShouldSkip(score, setting.SkipThreshold);

        try
        {
            using var logScope = scopes.CreateScope();
            var db = logScope.ServiceProvider.GetRequiredService<AiApiContext>();

            db.RagRetrievalGateLogs.Add(new RagRetrievalGateLog
            {
                Id = Guid.NewGuid(),
                WorkspaceId = input.WorkspaceId,
                CustomerId = input.CustomerId,
                ConversationId = input.ConversationId,
                Score = score,
                Threshold = setting.SkipThreshold,
                Outcome = score is null ? RetrievalGateOutcome.Failed
                    : skip ? RetrievalGateOutcome.Skipped : RetrievalGateOutcome.Searched,
                DurationMs = (int)watch.ElapsedMilliseconds,
                ChargeToman = price?.Toman ?? 0,
                CreatedAt = DateTime.Now
            });

            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Retrieval gate result could not be logged.");
        }

        return new RetrievalGateResult(!skip, price);
    }
}
