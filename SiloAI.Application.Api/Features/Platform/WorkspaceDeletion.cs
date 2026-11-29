using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SiloAI.Application.Api.Features;

/// <summary>
/// Removes everything a workspace owns, in batches so locks stay short. Idempotent: if it stops
/// halfway the next run simply continues. Usage and ledger rows are financial records and stay.
/// </summary>
public interface IWorkspaceDeletionService
{
    /// <summary>Deletes the workspace's data and marks it Deleted. The workspace must already be Deleting.</summary>
    Task PurgeAsync(Guid workspaceId, CancellationToken cancellationToken);
}

public sealed class WorkspaceDeletionService(AiApiContext context) : IWorkspaceDeletionService
{
    public async Task PurgeAsync(Guid workspaceId, CancellationToken cancellationToken)
    {
        if (workspaceId == WorkspaceDefaults.GlobalId)
            throw new InvalidOperationException("The global workspace cannot be deleted.");

        var workspace = await context.Workspaces.FirstOrDefaultAsync(w => w.Id == workspaceId, cancellationToken);
        if (workspace is null || workspace.Status == WorkspaceStatus.Deleted)
            return;

        if (workspace.Status != WorkspaceStatus.Deleting)
            throw new InvalidOperationException("The workspace must be marked Deleting first.");

        // Chunks first (they carry the workspace id and the vectors), then documents, then the rest.
        while (true)
        {
            var ids = await context.RagDocumentChunks
                .Where(c => c.WorkspaceId == workspaceId)
                .Select(c => c.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            if (ids.Count == 0)
                break;

            await context.RagDocumentChunks
                .Where(c => ids.Contains(c.Id))
                .ExecuteDeleteAsync(cancellationToken);
        }

        while (true)
        {
            var ids = await context.RagDocuments
                .Where(d => d.WorkspaceId == workspaceId)
                .Select(d => d.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            if (ids.Count == 0)
                break;

            await context.RagDocuments
                .Where(d => ids.Contains(d.Id))
                .ExecuteDeleteAsync(cancellationToken);
        }

        await context.AiChatSessions
            .Where(s => s.WorkspaceId == workspaceId)
            .ExecuteDeleteAsync(cancellationToken);

        await context.RagInstructions
            .Where(i => i.WorkspaceId == workspaceId)
            .ExecuteDeleteAsync(cancellationToken);

        // Keys bound to the workspace stop working for good; the rows stay for the audit trail.
        await context.AiApiKeys
            .Where(k => k.WorkspaceId == workspaceId && !k.IsRevoked)
            .ExecuteUpdateAsync(s => s.SetProperty(k => k.IsRevoked, true), cancellationToken);

        var now = DateTime.Now;
        await context.Workspaces
            .Where(w => w.Id == workspaceId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(w => w.Status, WorkspaceStatus.Deleted)
                .SetProperty(w => w.DeletedAt, now)
                .SetProperty(w => w.UpdatedAt, now), cancellationToken);
    }

    private const int BatchSize = 500;
}

public class DeleteWorkspaceCommandHandler(AiApiContext context, IWorkspaceDeletionService deletion)
    : IRequestHandler<DeleteWorkspaceCommand, bool>
{
    public async Task<bool> Handle(DeleteWorkspaceCommand request, CancellationToken cancellationToken)
    {
        var ext = WorkspaceExternalId.Normalize(request.ExternalId);

        var workspace = await context.Workspaces.FirstOrDefaultAsync(
            w => w.CustomerId == request.CustomerId && w.ExternalId == ext, cancellationToken);

        if (workspace is null)
            return false;

        if (workspace.Status == WorkspaceStatus.Deleted)
            return true;

        // From here on every call for this workspace answers 404, even if the purge below is cut short.
        workspace.Status = WorkspaceStatus.Deleting;
        workspace.UpdatedAt = DateTime.Now;
        await context.SaveChangesAsync(cancellationToken);

        await deletion.PurgeAsync(workspace.Id, cancellationToken);

        return true;
    }
}

/// <summary>Finishes deletions that were interrupted (the process stopped, the request was cancelled).</summary>
public sealed class WorkspaceDeletionResumeService(IServiceScopeFactory scopes, ILogger<WorkspaceDeletionResumeService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AiApiContext>();
                var deletion = scope.ServiceProvider.GetRequiredService<IWorkspaceDeletionService>();

                var pending = await db.Workspaces.AsNoTracking()
                    .Where(w => w.Status == WorkspaceStatus.Deleting)
                    .Select(w => w.Id)
                    .ToListAsync(stoppingToken);

                foreach (var id in pending)
                    await deletion.PurgeAsync(id, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Resuming workspace deletions failed");
            }

            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }
}
