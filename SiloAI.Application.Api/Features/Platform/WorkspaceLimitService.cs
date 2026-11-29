namespace SiloAI.Application.Api.Features;

/// <summary>Per-workspace limits (documents, storage, requests per day). Checked before any provider call.</summary>
public interface IWorkspaceLimitService
{
    /// <summary>Throws <see cref="TooManyRequestsException"/> when adding a document of <paramref name="newBytes"/> would exceed a limit.</summary>
    Task EnsureCanUploadAsync(Guid workspaceId, long newBytes, CancellationToken cancellationToken, bool countsAsNewDocument = true);

    /// <summary>Throws <see cref="TooManyRequestsException"/> when the workspace used up its requests for today.</summary>
    Task EnsureRequestAllowedAsync(Guid workspaceId, CancellationToken cancellationToken);
}

public sealed class WorkspaceLimitService(AiApiContext context) : IWorkspaceLimitService
{
    public async Task EnsureCanUploadAsync(Guid workspaceId, long newBytes, CancellationToken cancellationToken, bool countsAsNewDocument = true)
    {
        var limits = await LoadLimitsAsync(workspaceId, cancellationToken);
        if (limits is null || (limits.MaxDocuments is null && limits.MaxStorageMb is null))
            return;

        var stats = await context.RagDocuments.AsNoTracking()
            .Where(d => d.WorkspaceId == workspaceId)
            .GroupBy(d => 1)
            .Select(g => new { Count = g.Count(), Bytes = g.Sum(d => d.FileSize) })
            .FirstOrDefaultAsync(cancellationToken);

        var violation = WorkspaceLimitRules.CheckUpload(limits, stats?.Count ?? 0, stats?.Bytes ?? 0, newBytes, countsAsNewDocument);
        if (violation is not null)
            throw new TooManyRequestsException(violation.Code, violation.Message);
    }

    public async Task EnsureRequestAllowedAsync(Guid workspaceId, CancellationToken cancellationToken)
    {
        var limits = await LoadLimitsAsync(workspaceId, cancellationToken);
        if (limits?.MaxRequestsPerDay is null)
            return;

        var today = DateTime.Today;
        var used = await context.UsageRecords.AsNoTracking()
            .CountAsync(u => u.WorkspaceId == workspaceId && u.CreatedAt >= today, cancellationToken);

        var violation = WorkspaceLimitRules.CheckRequest(limits, used);
        if (violation is not null)
            throw new TooManyRequestsException(violation.Code, violation.Message);
    }

    private async Task<EffectiveWorkspaceLimits?> LoadLimitsAsync(Guid workspaceId, CancellationToken cancellationToken)
    {
        // The global workspace is the admin's own data: never limited.
        if (workspaceId == WorkspaceDefaults.GlobalId)
            return null;

        var row = await context.Workspaces.AsNoTracking()
            .Where(w => w.Id == workspaceId)
            .Select(w => new
            {
                w.MaxDocuments,
                w.MaxStorageMb,
                w.MaxRequestsPerDay,
                CustomerDocs = w.Customer != null ? w.Customer.DefaultMaxDocumentsPerWorkspace : null,
                CustomerMb = w.Customer != null ? w.Customer.DefaultMaxStorageMbPerWorkspace : null,
                CustomerRequests = w.Customer != null ? w.Customer.DefaultMaxRequestsPerWorkspacePerDay : null
            })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null
            ? null
            : WorkspaceLimitRules.Effective(
                row.MaxDocuments, row.MaxStorageMb, row.MaxRequestsPerDay,
                row.CustomerDocs, row.CustomerMb, row.CustomerRequests);
    }
}
