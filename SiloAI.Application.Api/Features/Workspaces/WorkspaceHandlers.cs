namespace SiloAI.Application.Api.Features;

/// <summary>Workspace management (admin): list, create, rename, delete an empty one.</summary>
internal static class WorkspaceMapping
{
    public static WorkspaceDto ToDto(Workspace w, int customerCount, int documentCount, int instructionCount) => new()
    {
        Id = w.Id,
        Name = w.Name,
        Description = w.Description,
        CreatedAt = w.CreatedAt,
        CustomerCount = customerCount,
        DocumentCount = documentCount,
        InstructionCount = instructionCount
    };
}

public class GetAllWorkspacesQueryHandler(AiApiContext context) : IRequestHandler<GetAllWorkspacesQuery, List<WorkspaceDto>>
{
    public async Task<List<WorkspaceDto>> Handle(GetAllWorkspacesQuery request, CancellationToken cancellationToken)
    {
        var customerCounts = await context.Customers.AsNoTracking()
            .GroupBy(c => c.WorkspaceId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

        var documentCounts = await context.RagDocuments.AsNoTracking()
            .GroupBy(d => d.WorkspaceId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

        var instructionCounts = await context.RagInstructions.AsNoTracking()
            .GroupBy(i => i.WorkspaceId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

        var workspaces = await context.Workspaces.AsNoTracking()
            .OrderBy(w => w.Name)
            .ToListAsync(cancellationToken);

        return workspaces
            .Select(w => WorkspaceMapping.ToDto(
                w,
                customerCounts.GetValueOrDefault(w.Id),
                documentCounts.GetValueOrDefault(w.Id),
                instructionCounts.GetValueOrDefault(w.Id)))
            .ToList();
    }
}

public class CreateWorkspaceCommandHandler(AiApiContext context) : IRequestHandler<CreateWorkspaceCommand, WorkspaceDto>
{
    public async Task<WorkspaceDto> Handle(CreateWorkspaceCommand request, CancellationToken cancellationToken)
    {
        var invalid = WorkspaceRules.Validate(request.Name, request.Description);

        if (invalid is not null)
            throw new SiloValidationException(new List<ValidationResult> { new ValidationResult(invalid) });

        var name = request.Name.Trim();

        if (await context.Workspaces.AnyAsync(w => w.Name == name, cancellationToken))
            throw new SiloValidationException(new List<ValidationResult> { new ValidationResult("فضای کاری با این نام قبلاً ثبت شده است.") });

        var workspace = new Workspace
        {
            Name = name,
            Description = RagInstructionRules.NormalizeOptional(request.Description),
            CreatedAt = DateTime.Now
        };

        context.Workspaces.Add(workspace);
        await context.SaveChangesAsync(cancellationToken);

        return WorkspaceMapping.ToDto(workspace, 0, 0, 0);
    }
}

public class UpdateWorkspaceCommandHandler(AiApiContext context) : IRequestHandler<UpdateWorkspaceCommand, WorkspaceDto?>
{
    public async Task<WorkspaceDto?> Handle(UpdateWorkspaceCommand request, CancellationToken cancellationToken)
    {
        var workspace = await context.Workspaces.FirstOrDefaultAsync(w => w.Id == request.Id, cancellationToken);

        if (workspace is null)
            return null;

        var invalid = WorkspaceRules.Validate(request.Name, request.Description);

        if (invalid is not null)
            throw new SiloValidationException(new List<ValidationResult> { new ValidationResult(invalid) });

        var name = request.Name.Trim();

        if (await context.Workspaces.AnyAsync(w => w.Id != workspace.Id && w.Name == name, cancellationToken))
            throw new SiloValidationException(new List<ValidationResult> { new ValidationResult("فضای کاری با این نام قبلاً ثبت شده است.") });

        workspace.Name = name;
        workspace.Description = RagInstructionRules.NormalizeOptional(request.Description);

        await context.SaveChangesAsync(cancellationToken);

        return WorkspaceMapping.ToDto(
            workspace,
            await context.Customers.CountAsync(c => c.WorkspaceId == workspace.Id, cancellationToken),
            await context.RagDocuments.CountAsync(d => d.WorkspaceId == workspace.Id, cancellationToken),
            await context.RagInstructions.CountAsync(i => i.WorkspaceId == workspace.Id, cancellationToken));
    }
}

public class DeleteWorkspaceCommandHandler(AiApiContext context) : IRequestHandler<DeleteWorkspaceCommand, bool>
{
    public async Task<bool> Handle(DeleteWorkspaceCommand request, CancellationToken cancellationToken)
    {
        var workspace = await context.Workspaces.FirstOrDefaultAsync(w => w.Id == request.Id, cancellationToken);

        if (workspace is null)
            return false;

        // Customers, documents and instructions are never deleted along with a workspace.
        var blocked = WorkspaceRules.DeleteBlockedReason(
            await context.Customers.CountAsync(c => c.WorkspaceId == workspace.Id, cancellationToken),
            await context.RagDocuments.CountAsync(d => d.WorkspaceId == workspace.Id, cancellationToken),
            await context.RagInstructions.CountAsync(i => i.WorkspaceId == workspace.Id, cancellationToken));

        if (blocked is not null)
            throw new SiloValidationException(new List<ValidationResult> { new ValidationResult(blocked) });

        context.Workspaces.Remove(workspace);
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }
}
