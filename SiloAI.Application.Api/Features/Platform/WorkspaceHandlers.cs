namespace SiloAI.Application.Api.Features;

internal static class WorkspaceMapping
{
    public static WorkspaceDto ToDto(Workspace w, string? customerName = null) => new()
    {
        Id = w.Id,
        CustomerId = w.CustomerId,
        CustomerName = customerName,
        ExternalId = w.ExternalId,
        Name = w.Name,
        Status = w.Status,
        MaxDocuments = w.MaxDocuments,
        MaxStorageMb = w.MaxStorageMb,
        MaxRequestsPerDay = w.MaxRequestsPerDay,
        CreatedAt = w.CreatedAt,
        UpdatedAt = w.UpdatedAt
    };

    public static string? ValidateLimits(int? maxDocuments, int? maxStorageMb, int? maxRequestsPerDay)
    {
        if (maxDocuments is < 0 || maxStorageMb is < 0 || maxRequestsPerDay is < 0)
            return "Limits cannot be negative.";

        return null;
    }

    /// <summary>Fills document count, storage, requests today and this month's charge for the given workspaces.</summary>
    public static async Task FillStatsAsync(AiApiContext context, List<WorkspaceDto> items, CancellationToken cancellationToken)
    {
        if (items.Count == 0)
            return;

        var ids = items.Select(i => i.Id).ToList();

        var docs = await context.RagDocuments.AsNoTracking()
            .Where(d => ids.Contains(d.WorkspaceId))
            .GroupBy(d => d.WorkspaceId)
            .Select(g => new { Id = g.Key, Count = g.Count(), Bytes = g.Sum(d => d.FileSize) })
            .ToListAsync(cancellationToken);

        var today = DateTime.Today;
        var monthStart = new DateTime(today.Year, today.Month, 1);

        var usage = await context.UsageRecords.AsNoTracking()
            .Where(u => u.WorkspaceId != null && ids.Contains(u.WorkspaceId.Value) && u.CreatedAt >= monthStart)
            .GroupBy(u => u.WorkspaceId!.Value)
            .Select(g => new
            {
                Id = g.Key,
                Today = g.Count(u => u.CreatedAt >= today),
                Charge = g.Sum(u => u.ChargeToman)
            })
            .ToListAsync(cancellationToken);

        foreach (var item in items)
        {
            var d = docs.FirstOrDefault(x => x.Id == item.Id);
            item.DocumentCount = d?.Count ?? 0;
            item.StorageBytes = d?.Bytes ?? 0;

            var u = usage.FirstOrDefault(x => x.Id == item.Id);
            item.RequestsToday = u?.Today ?? 0;
            item.ChargeTomanThisMonth = u?.Charge ?? 0;
        }
    }

    public static Task<Workspace?> FindAsync(AiApiContext context, int customerId, string externalId, CancellationToken cancellationToken)
    {
        var ext = WorkspaceExternalId.Normalize(externalId);
        return context.Workspaces.FirstOrDefaultAsync(
            w => w.CustomerId == customerId && w.ExternalId == ext
                 && w.Status != WorkspaceStatus.Deleting && w.Status != WorkspaceStatus.Deleted,
            cancellationToken);
    }
}

public class CreateWorkspaceCommandHandler(AiApiContext context) : IRequestHandler<CreateWorkspaceCommand, WorkspaceDto>
{
    public async Task<WorkspaceDto> Handle(CreateWorkspaceCommand request, CancellationToken cancellationToken)
    {
        var body = request.Body;

        var invalid = WorkspaceExternalId.Validate(body.ExternalId);
        if (invalid is not null)
            throw new BadRequestException(invalid);

        var limitError = WorkspaceMapping.ValidateLimits(body.MaxDocuments, body.MaxStorageMb, body.MaxRequestsPerDay);
        if (limitError is not null)
            throw new BadRequestException(limitError);

        var customerName = await context.Customers.AsNoTracking()
            .Where(c => c.Id == request.CustomerId)
            .Select(c => c.Name)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Customer not found.");

        var externalId = WorkspaceExternalId.Normalize(body.ExternalId);

        var exists = await context.Workspaces.AnyAsync(
            w => w.CustomerId == request.CustomerId && w.ExternalId == externalId, cancellationToken);
        if (exists)
            throw new BadRequestException($"Workspace '{externalId}' already exists.");

        var now = DateTime.Now;
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            CustomerId = request.CustomerId,
            ExternalId = externalId,
            Name = string.IsNullOrWhiteSpace(body.Name) ? externalId : body.Name.Trim(),
            Status = WorkspaceStatus.Active,
            MaxDocuments = body.MaxDocuments,
            MaxStorageMb = body.MaxStorageMb,
            MaxRequestsPerDay = body.MaxRequestsPerDay,
            CreatedAt = now,
            UpdatedAt = now
        };

        context.Workspaces.Add(workspace);
        await context.SaveChangesAsync(cancellationToken);

        return WorkspaceMapping.ToDto(workspace, customerName);
    }
}

public class UpdateWorkspaceCommandHandler(AiApiContext context) : IRequestHandler<UpdateWorkspaceCommand, WorkspaceDto?>
{
    public async Task<WorkspaceDto?> Handle(UpdateWorkspaceCommand request, CancellationToken cancellationToken)
    {
        var body = request.Body;

        var limitError = WorkspaceMapping.ValidateLimits(body.MaxDocuments, body.MaxStorageMb, body.MaxRequestsPerDay);
        if (limitError is not null)
            throw new BadRequestException(limitError);

        var workspace = await WorkspaceMapping.FindAsync(context, request.CustomerId, request.ExternalId, cancellationToken);
        if (workspace is null)
            return null;

        if (!string.IsNullOrWhiteSpace(body.Name))
            workspace.Name = body.Name.Trim();

        workspace.MaxDocuments = body.MaxDocuments;
        workspace.MaxStorageMb = body.MaxStorageMb;
        workspace.MaxRequestsPerDay = body.MaxRequestsPerDay;
        workspace.UpdatedAt = DateTime.Now;

        await context.SaveChangesAsync(cancellationToken);

        return WorkspaceMapping.ToDto(workspace);
    }
}

public class SetWorkspaceStatusCommandHandler(AiApiContext context) : IRequestHandler<SetWorkspaceStatusCommand, WorkspaceDto?>
{
    public async Task<WorkspaceDto?> Handle(SetWorkspaceStatusCommand request, CancellationToken cancellationToken)
    {
        var workspace = await WorkspaceMapping.FindAsync(context, request.CustomerId, request.ExternalId, cancellationToken);
        if (workspace is null)
            return null;

        workspace.Status = request.Suspend ? WorkspaceStatus.Suspended : WorkspaceStatus.Active;
        workspace.UpdatedAt = DateTime.Now;

        await context.SaveChangesAsync(cancellationToken);

        return WorkspaceMapping.ToDto(workspace);
    }
}

public class GetWorkspacesQueryHandler(AiApiContext context) : IRequestHandler<GetWorkspacesQuery, List<WorkspaceDto>>
{
    public async Task<List<WorkspaceDto>> Handle(GetWorkspacesQuery request, CancellationToken cancellationToken)
    {
        var query = context.Workspaces.AsNoTracking()
            .Where(w => w.Status != WorkspaceStatus.Deleted);

        query = request.CustomerId is { } customerId
            ? query.Where(w => w.CustomerId == customerId)
            : query.Where(w => w.CustomerId != null);

        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(w => w.Status == request.Status);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(w => w.ExternalId.Contains(term) || w.Name.Contains(term));
        }

        var rows = await query
            .OrderByDescending(w => w.CreatedAt)
            .Select(w => new { Workspace = w, CustomerName = w.Customer != null ? w.Customer.Name : null })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => WorkspaceMapping.ToDto(r.Workspace, r.CustomerName)).ToList();

        await WorkspaceMapping.FillStatsAsync(context, items, cancellationToken);

        return items;
    }
}

public class GetWorkspaceQueryHandler(AiApiContext context) : IRequestHandler<GetWorkspaceQuery, WorkspaceDto?>
{
    public async Task<WorkspaceDto?> Handle(GetWorkspaceQuery request, CancellationToken cancellationToken)
    {
        var ext = WorkspaceExternalId.Normalize(request.ExternalId);

        var row = await context.Workspaces.AsNoTracking()
            .Where(w => w.CustomerId == request.CustomerId && w.ExternalId == ext
                        && w.Status != WorkspaceStatus.Deleting && w.Status != WorkspaceStatus.Deleted)
            .Select(w => new { Workspace = w, CustomerName = w.Customer != null ? w.Customer.Name : null })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
            return null;

        var dto = WorkspaceMapping.ToDto(row.Workspace, row.CustomerName);
        await WorkspaceMapping.FillStatsAsync(context, [dto], cancellationToken);

        return dto;
    }
}

public class UpdateCustomerWorkspaceDefaultsCommandHandler(AiApiContext context)
    : IRequestHandler<UpdateCustomerWorkspaceDefaultsCommand, bool>
{
    public async Task<bool> Handle(UpdateCustomerWorkspaceDefaultsCommand request, CancellationToken cancellationToken)
    {
        var limitError = WorkspaceMapping.ValidateLimits(
            request.DefaultMaxDocumentsPerWorkspace,
            request.DefaultMaxStorageMbPerWorkspace,
            request.DefaultMaxRequestsPerWorkspacePerDay);
        if (limitError is not null)
            throw new BadRequestException(limitError);

        var customer = await context.Customers.FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken);
        if (customer is null)
            return false;

        customer.DefaultMaxDocumentsPerWorkspace = request.DefaultMaxDocumentsPerWorkspace;
        customer.DefaultMaxStorageMbPerWorkspace = request.DefaultMaxStorageMbPerWorkspace;
        customer.DefaultMaxRequestsPerWorkspacePerDay = request.DefaultMaxRequestsPerWorkspacePerDay;

        await context.SaveChangesAsync(cancellationToken);

        return true;
    }
}
