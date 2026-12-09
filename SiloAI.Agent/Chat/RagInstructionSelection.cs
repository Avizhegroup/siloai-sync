using Microsoft.EntityFrameworkCore;
using SiloAI.Application.Shared.Features;
using SiloAI.Domains;

namespace SiloAI.Agent.Chat;

/// <summary>
/// Which instructions a customer's chats (chat, voice chat, image generation, image analysis, file
/// tasks) use. Instructions are customer-wide: a customer's own instructions are merged over the
/// legacy shared ones (rows without a customer). Per kind: if the customer has its own regular
/// instructions they replace the shared regular ones; if it has its own systematic (message
/// template) instruction it replaces the shared one. A kind the customer does not override falls
/// back to the shared rows, so a customer that only customizes its tone still has a working
/// message template, and a customer with no instructions at all behaves exactly as before.
/// </summary>
public static class RagInstructionSelection
{
    public static IReadOnlyList<CachedRagInstruction> Merge(
        IEnumerable<CachedRagInstruction> shared,
        IEnumerable<CachedRagInstruction> customer)
    {
        var (regular, systematic) = Pick(shared, customer);

        return regular.OrderBy(r => r.CreateDateTime)
            .Concat(systematic.OrderBy(r => r.CreateDateTime))
            .ToList();
    }

    /// <summary>The same per-kind choice as <see cref="Merge"/>, ordered by creation time only (for callers that never separated kinds).</summary>
    public static IReadOnlyList<CachedRagInstruction> MergeByCreation(
        IEnumerable<CachedRagInstruction> shared,
        IEnumerable<CachedRagInstruction> customer)
    {
        var (regular, systematic) = Pick(shared, customer);

        return regular.Concat(systematic).OrderBy(r => r.CreateDateTime).ToList();
    }

    private static (IEnumerable<CachedRagInstruction> Regular, IEnumerable<CachedRagInstruction> Systematic) Pick(
        IEnumerable<CachedRagInstruction> shared, IEnumerable<CachedRagInstruction> customer)
    {
        var sharedRows = shared.ToList();
        var customerRows = customer.ToList();

        var regular = customerRows.Any(r => !r.IsSystematic)
            ? customerRows.Where(r => !r.IsSystematic)
            : sharedRows.Where(r => !r.IsSystematic);

        var systematic = customerRows.Any(r => r.IsSystematic)
            ? customerRows.Where(r => r.IsSystematic)
            : sharedRows.Where(r => r.IsSystematic);

        return (regular.ToList(), systematic.ToList());
    }

    /// <summary>
    /// The scope of a customer's chats: its workspace is looked up here, so callers only pass the
    /// customer (null = none: such a caller gets no instructions, as it has no workspace).
    /// </summary>
    private static async Task<DataScope> ScopeOfCustomerAsync(AiApiContext context, int? customerId, CancellationToken cancellationToken)
    {
        int? workspaceId = null;

        if (customerId is { } id)
        {
            workspaceId = await context.Customers
                .AsNoTracking()
                .Where(c => c.Id == id)
                .Select(c => (int?)c.WorkspaceId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return new DataScope(customerId, null, false, workspaceId);
    }

    /// <summary>Loads (and caches) the instructions for a DocType as <paramref name="customerId"/> sees them: its workspace's workspace-wide ones plus its own (null = none).</summary>
    public static Task<IReadOnlyList<CachedRagInstruction>> LoadAsync(
        AiApiContext context, ChatAgentCache cache, int docType, int? customerId, CancellationToken cancellationToken)
        => cache.GetOrCreateInstructionsAsync(docType, customerId ?? 0, async () =>
        {
            var scope = await ScopeOfCustomerAsync(context, customerId, cancellationToken);

            var rows = await context.RagInstructions
                .AsNoTracking()
                .Where(scope.ApplicableInstructions())
                .Where(p => p.DocType == docType && p.IsActive)
                .Select(p => new { p.CustomerId, p.Content, p.IsSystematic, p.CreateDateTime })
                .ToListAsync(cancellationToken);

            return Merge(
                rows.Where(r => r.CustomerId == null).Select(r => new CachedRagInstruction(r.Content, r.IsSystematic, r.CreateDateTime)),
                rows.Where(r => r.CustomerId != null).Select(r => new CachedRagInstruction(r.Content, r.IsSystematic, r.CreateDateTime)));
        });

    /// <summary>
    /// Same as <see cref="LoadAsync"/> for callers that select instructions by (DocType, Key) and do
    /// not separate regular from systematic ones (image generation, image analysis, file tasks).
    /// <paramref name="key"/> null or empty selects the instructions without a key.
    /// </summary>
    public static Task<IReadOnlyList<CachedRagInstruction>> LoadForKeyAsync(
        AiApiContext context, ChatAgentCache cache, int docType, string? key, int? customerId, CancellationToken cancellationToken)
    {
        var hasKey = !string.IsNullOrWhiteSpace(key);

        return cache.GetOrCreateInstructionsAsync(docType, hasKey ? key! : string.Empty, customerId ?? 0, async () =>
        {
            var scope = await ScopeOfCustomerAsync(context, customerId, cancellationToken);

            var rows = await context.RagInstructions
                .AsNoTracking()
                .Where(scope.ApplicableInstructions())
                .Where(p => p.DocType == docType && p.IsActive
                            && (hasKey ? p.Key == key : (p.Key == null || p.Key == "")))
                .Select(p => new { p.CustomerId, p.Content, p.IsSystematic, p.CreateDateTime })
                .ToListAsync(cancellationToken);

            return MergeByCreation(
                rows.Where(r => r.CustomerId == null).Select(r => new CachedRagInstruction(r.Content, r.IsSystematic, r.CreateDateTime)),
                rows.Where(r => r.CustomerId != null).Select(r => new CachedRagInstruction(r.Content, r.IsSystematic, r.CreateDateTime)));
        });
    }
}
