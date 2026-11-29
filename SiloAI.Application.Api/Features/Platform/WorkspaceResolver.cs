namespace SiloAI.Application.Api.Features;

/// <summary>Turns "who called + which header" into a usable workspace id, or rejects the call.</summary>
public interface IWorkspaceResolver
{
    Task<Guid> ResolveAsync(CallerKey? key, string? headerValue, CancellationToken cancellationToken);
}

/// <summary>
/// Executes the decision made by <see cref="WorkspaceResolutionRules"/>: looks the workspace up
/// (or auto-creates it for keys that allow it) and refuses suspended / deleted ones.
/// </summary>
public sealed class WorkspaceResolver(AiApiContext context) : IWorkspaceResolver
{
    public async Task<Guid> ResolveAsync(CallerKey? key, string? headerValue, CancellationToken cancellationToken)
    {
        var plan = WorkspaceResolutionRules.Decide(key, headerValue);

        switch (plan.Kind)
        {
            case WorkspaceResolutionKind.Global:
                return WorkspaceDefaults.GlobalId;

            case WorkspaceResolutionKind.Reject:
                throw plan.ErrorStatus == 403
                    ? new ForbiddenException(plan.Error ?? "Forbidden.")
                    : new BadRequestException(plan.Error ?? "Bad request.");

            case WorkspaceResolutionKind.ByInternalId:
            {
                var admin = await context.Workspaces.AsNoTracking()
                    .FirstOrDefaultAsync(w => w.Id == plan.WorkspaceId, cancellationToken)
                    ?? throw new NotFoundException("Workspace not found.");

                // Admins may still manage a suspended workspace; a deleted one is gone.
                if (admin.Status is WorkspaceStatus.Deleting or WorkspaceStatus.Deleted)
                    throw new NotFoundException("Workspace not found.");

                return admin.Id;
            }

            case WorkspaceResolutionKind.Bound:
            {
                var bound = await context.Workspaces.AsNoTracking()
                    .FirstOrDefaultAsync(w => w.Id == plan.WorkspaceId, cancellationToken)
                    ?? throw new NotFoundException("Workspace not found.");

                if (plan.ExternalId is not null
                    && !string.Equals(plan.ExternalId, bound.ExternalId, StringComparison.Ordinal))
                    throw new ForbiddenException("This API key belongs to a different workspace.");

                ThrowIfUnusable(bound);
                return bound.Id;
            }

            case WorkspaceResolutionKind.ByExternalId:
            {
                var customerId = plan.CustomerId!.Value;
                var externalId = plan.ExternalId!;

                var workspace = await context.Workspaces.AsNoTracking()
                    .FirstOrDefaultAsync(w => w.CustomerId == customerId && w.ExternalId == externalId, cancellationToken);

                if (workspace is null)
                {
                    if (!plan.AutoCreate)
                        throw new NotFoundException("Workspace not found. Create it first with a management key.");

                    workspace = await CreateAsync(customerId, externalId, cancellationToken);
                }

                ThrowIfUnusable(workspace);
                return workspace.Id;
            }

            default:
                throw new ForbiddenException("Forbidden.");
        }
    }

    private static void ThrowIfUnusable(Workspace workspace)
    {
        var problem = WorkspaceResolutionRules.CheckStatus(workspace.Status);
        if (problem is null)
            return;

        if (problem.Value.Status == 403)
            throw new ForbiddenException(problem.Value.Message);

        throw new NotFoundException(problem.Value.Message);
    }

    private async Task<Workspace> CreateAsync(int customerId, string externalId, CancellationToken cancellationToken)
    {
        var now = DateTime.Now;
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            ExternalId = externalId,
            Name = externalId,
            Status = WorkspaceStatus.Active,
            CreatedAt = now,
            UpdatedAt = now
        };

        context.Workspaces.Add(workspace);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return workspace;
        }
        catch (DbUpdateException)
        {
            // Two first calls raced: the unique (customer, external id) index let only one in.
            context.Entry(workspace).State = EntityState.Detached;

            return await context.Workspaces.AsNoTracking()
                .FirstAsync(w => w.CustomerId == customerId && w.ExternalId == externalId, cancellationToken);
        }
    }
}
