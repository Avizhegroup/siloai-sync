using Microsoft.EntityFrameworkCore;
using SiloAI.Domains;

namespace SiloAI.Agent.Chat;

/// <summary>
/// Which instructions a workspace sees: its own overrides, merged over the global ones.
/// Per kind: if the workspace has its own regular instructions they replace the global regular
/// ones; if it has its own systematic (message template) instruction it replaces the global one.
/// A kind the workspace does not override falls back to the global rows, so a workspace that only
/// customizes its tone still has a working message template.
/// </summary>
public static class RagInstructionSelection
{
    public static IReadOnlyList<CachedRagInstruction> Merge(
        IEnumerable<CachedRagInstruction> global,
        IEnumerable<CachedRagInstruction> workspace)
    {
        var globalRows = global.ToList();
        var workspaceRows = workspace.ToList();

        var regular = workspaceRows.Any(r => !r.IsSystematic)
            ? workspaceRows.Where(r => !r.IsSystematic)
            : globalRows.Where(r => !r.IsSystematic);

        var systematic = workspaceRows.Any(r => r.IsSystematic)
            ? workspaceRows.Where(r => r.IsSystematic)
            : globalRows.Where(r => r.IsSystematic);

        return regular.OrderBy(r => r.CreateDateTime)
            .Concat(systematic.OrderBy(r => r.CreateDateTime))
            .ToList();
    }

    /// <summary>Loads (and caches) the instructions for a DocType as <paramref name="workspaceId"/> sees them.</summary>
    public static Task<IReadOnlyList<CachedRagInstruction>> LoadAsync(
        AiApiContext context, ChatAgentCache cache, int docType, Guid workspaceId, CancellationToken cancellationToken)
        => cache.GetOrCreateInstructionsAsync(docType, workspaceId, async () =>
        {
            var tenant = WorkspaceDefaults.InstructionScope(workspaceId);

            var rows = await context.RagInstructions
                .AsNoTracking()
                .Where(p => p.DocType == docType && p.IsActive
                            && (p.WorkspaceId == null || p.WorkspaceId == tenant))
                .Select(p => new { p.WorkspaceId, p.Content, p.IsSystematic, p.CreateDateTime })
                .ToListAsync(cancellationToken);

            return Merge(
                rows.Where(r => r.WorkspaceId == null).Select(r => new CachedRagInstruction(r.Content, r.IsSystematic, r.CreateDateTime)),
                rows.Where(r => r.WorkspaceId != null).Select(r => new CachedRagInstruction(r.Content, r.IsSystematic, r.CreateDateTime)));
        });
}
