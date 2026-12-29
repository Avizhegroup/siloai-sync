using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SiloAI.Application.Shared.Contracts.AiModels;
using SiloAI.Application.Shared.Contracts.Customers;
using SiloAI.Application.Shared.Contracts.Financial;
using SiloAI.Application.Shared.Contracts.Rag;
using SiloAI.Application.Shared.Features;
using SiloAI.Domains;

namespace SiloAI.Agent.Rag;

/// <summary>
/// Reranks the candidate passages of a RAG search with the model assigned to
/// <see cref="UsageFeature.Reranking"/> using the native rerank API. Reported token usage is billed
/// to the calling customer. Reranking is an optional refinement and never makes a search fail:
/// when it is switched off, unassigned, unaffordable or the model errs, <c>null</c> is returned and the
/// search keeps its vector + keyword order. See docs/Reranking.md.
/// </summary>
public sealed class LlmRagRerankService(
    IAiModelResolver modelResolver,
    IRerankInvoker invoker,
    IPricingEngine pricingEngine,
    ICreditLedgerService ledgerService,
    ICustomerContext caller,
    IOptions<RetrievalSufficiencyOptions> sufficiencyOptions,
    ILogger<LlmRagRerankService> logger) : IRagRerankService
{
    public async Task<IReadOnlyList<RerankedItem>?> RerankAsync(
        string query, IReadOnlyList<string> passages, int topK, CancellationToken cancellationToken)
    {
        var options = sufficiencyOptions.Value;

        if (!options.Enabled || passages.Count < 2 || topK < 1 || string.IsNullOrWhiteSpace(query))
            return null;

        // The billing identity: the key's customer; an admin (no customer) is not billed.
        var customerId = caller.CustomerId;

        var model = await modelResolver.TryResolveAsync(customerId, UsageFeature.Reranking, cancellationToken);

        if (model is null)
        {
            logger.LogInformation("No reranking model is assigned for customer {CustomerId}; keeping the original order.", customerId);
            return null;
        }

        if (model.Kind != AiModelKind.Reranking || !model.SupportsTextInput || !model.SupportsTextOutput)
        {
            logger.LogWarning(
                "Model '{Model}' is assigned to reranking but is not a reranking model; search results are not reranked.",
                model.Identifier);

            return null;
        }

        // The customer must be able to pay for the call; otherwise the search simply stays unreranked.
        if (customerId is { } payer && !await CanPayAsync(ledgerService, payer, cancellationToken))
        {
            logger.LogInformation("Reranking was skipped for customer {CustomerId} because credit is unavailable.", payer);
            return null;
        }

        RerankInvocation invocation;

        try
        {
            invocation = await invoker.InvokeAsync(
                model, RerankRules.Truncate(query, RerankRules.MaxQueryChars),
                passages.Select(p => RerankRules.Truncate(p, options.RerankMaxPassageChars)).ToList(),
                Math.Min(topK, passages.Count), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Reranking model '{Model}' failed; keeping the original order.", model.Identifier);

            return null;
        }

        if (customerId is { } customer)
        {
            if (invocation.InputTokens is null)
                logger.LogError("Reranking model '{Model}' returned no billable token usage or uses search-unit billing for customer {CustomerId}; the call could not be billed. Reconcile provider charges manually.", model.Identifier, customer);
            else
                await TryBillAsync(customer, model, invocation, cancellationToken);
        }

        var ordered = ParseResults(invocation.Text, passages.Count, Math.Min(topK, passages.Count));
        if (ordered is null)
            logger.LogWarning("Reranking model '{Model}' returned invalid or incomplete results; keeping the original order.", model.Identifier);

        return ordered;
    }

    internal static IReadOnlyList<RerankedItem>? ParseResults(string text, int passageCount, int expectedCount)
    {
        try
        {
            using var json = JsonDocument.Parse(text);
            if (json.RootElement.ValueKind != JsonValueKind.Object ||
                !json.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array ||
                expectedCount <= 0 || results.GetArrayLength() != expectedCount)
                return null;

            var items = new List<RerankedItem>(expectedCount);
            var indices = new HashSet<int>();
            foreach (var item in results.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object ||
                    !item.TryGetProperty("index", out var indexValue) || indexValue.ValueKind != JsonValueKind.Number || !indexValue.TryGetInt32(out var index) ||
                    index < 0 || index >= passageCount || !indices.Add(index) ||
                    !item.TryGetProperty("relevance_score", out var scoreValue) || scoreValue.ValueKind != JsonValueKind.Number ||
                    !scoreValue.TryGetDouble(out var score) || !double.IsFinite(score) || score < 0 || score > 1)
                    return null;
                items.Add(new RerankedItem(index, score));
            }
            return items.OrderByDescending(item => item.Score).ThenBy(item => item.Index).ToList();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// A customer set to stop on insufficient credit must have a balance above zero; one that is allowed
    /// to go negative can always pay. A failing status check means "not sure": skip reranking.
    /// </summary>
    private async Task<bool> CanPayAsync(ICreditLedgerService ledger, int customerId, CancellationToken cancellationToken)
    {
        try
        {
            var status = await ledger.GetCreditStatusAsync(customerId, cancellationToken);

            return !status.StopOnInsufficientCredit || status.BalanceToman > 0m;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not check reranking credit for customer {CustomerId}; keeping the original order.", customerId);
            return false;
        }
    }

    private async Task TryBillAsync(int customerId, ResolvedAiModel model, RerankInvocation usage, CancellationToken cancellationToken)
    {
        try
        {
            var charge = await pricingEngine.CalculateAsync(
                customerId,
                new TokenUsageInput(usage.InputTokens!.Value, usage.CachedInputTokens, usage.OutputTokens),
                UsageFeature.Reranking,
                model.AiModelId,
                cancellationToken);

            var record = new UsageRecord
            {
                Id = Guid.NewGuid(),
                CustomerId = customerId,
                Feature = UsageFeature.Reranking,
                Model = model.Identifier,
                InputTokens = ToInt(usage.InputTokens!.Value),
                CachedTokens = ToInt(usage.CachedInputTokens),
                OutputTokens = ToInt(usage.OutputTokens),
                CostUsd = charge.CostUsd,
                FxRateUsed = charge.FxRateUsed,
                MultiplierUsed = charge.MultiplierUsed,
                FloorTomanUsed = charge.FloorTomanUsed,
                ChargeToman = charge.ChargeToman,
                ConversationId = null,
                CreatedAt = DateTime.Now
            };

            // One movement per model call; the key is unique per call (a search is not retried as a unit).
            await ledgerService.ChargeAsync(customerId, charge, record, $"rerank:{record.Id:N}", cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The results are already computed: a billing problem is logged loudly, it does not fail the search.
            logger.LogError(ex, "Reranking call of customer {CustomerId} on '{Model}' could not be billed.", customerId, model.Identifier);
        }
    }

    private static int ToInt(long value) => (int)Math.Clamp(value, 0, int.MaxValue);
}
