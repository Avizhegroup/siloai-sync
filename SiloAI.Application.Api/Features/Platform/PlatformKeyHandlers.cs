namespace SiloAI.Application.Api.Features;

internal static class PlatformKeyMapping
{
    public static ApiKeyDto ToDto(AiApiKey k, string? workspaceExternalId, string? plainKey = null) => new()
    {
        Id = k.Id,
        Label = k.Label,
        ExpiresAt = k.ExpiresAt,
        IsRevoked = k.IsRevoked,
        CreatedAt = k.CreatedAt,
        KeyValue = plainKey,
        CustomerId = k.CustomerId,
        Kind = k.Kind,
        Scope = k.Scope,
        WorkspaceId = k.WorkspaceId,
        WorkspaceExternalId = workspaceExternalId,
        AutoCreateWorkspaces = k.AutoCreateWorkspaces,
        RateLimitPerMinute = k.RateLimitPerMinute
    };
}

/// <summary>Issues a Runtime key (platform API, Management key caller) or any key (admin UI).</summary>
public class IssuePlatformKeyCommandHandler(AiApiContext context) : IRequestHandler<IssuePlatformKeyCommand, ApiKeyDto>
{
    public async Task<ApiKeyDto> Handle(IssuePlatformKeyCommand request, CancellationToken cancellationToken)
    {
        var body = request.Body;

        if (string.IsNullOrWhiteSpace(body.Label))
            throw new BadRequestException("Label is required.");

        if (body.ExpiresAt <= DateTime.Now)
            throw new BadRequestException("The expiry date must be in the future.");

        if (body.RateLimitPerMinute is <= 0)
            throw new BadRequestException("The rate limit must be greater than zero.");

        if (!Enum.IsDefined(body.Scope) || body.Scope == ApiKeyScope.Legacy)
            throw new BadRequestException("Scope must be CustomerWide or WorkspaceBound.");

        var customerExists = await context.Customers.AnyAsync(c => c.Id == request.CustomerId, cancellationToken);
        if (!customerExists)
            throw new NotFoundException("Customer not found.");

        Guid? workspaceId = null;
        string? workspaceExternalId = null;

        if (body.Scope == ApiKeyScope.WorkspaceBound)
        {
            var invalid = WorkspaceExternalId.Validate(body.WorkspaceExternalId);
            if (invalid is not null)
                throw new BadRequestException(invalid);

            var ext = WorkspaceExternalId.Normalize(body.WorkspaceExternalId);
            var workspace = await WorkspaceMapping.FindAsync(context, request.CustomerId, ext, cancellationToken)
                ?? throw new NotFoundException("Workspace not found.");

            workspaceId = workspace.Id;
            workspaceExternalId = workspace.ExternalId;
        }

        var (plain, hash) = ApiKeySecret.Generate();

        var apiKey = new AiApiKey
        {
            KeyValue = hash,
            Label = body.Label.Trim(),
            ExpiresAt = body.ExpiresAt,
            IsRevoked = false,
            CreatedAt = DateTime.Now,
            CustomerId = request.CustomerId,
            Kind = request.Kind,
            Scope = body.Scope,
            WorkspaceId = workspaceId,
            AutoCreateWorkspaces = body.AutoCreateWorkspaces && body.Scope == ApiKeyScope.CustomerWide,
            RateLimitPerMinute = body.RateLimitPerMinute
        };

        context.AiApiKeys.Add(apiKey);
        await context.SaveChangesAsync(cancellationToken);

        // The secret is returned this once; only its hash is stored.
        return PlatformKeyMapping.ToDto(apiKey, workspaceExternalId, plain);
    }
}

public class GetPlatformKeysQueryHandler(AiApiContext context) : IRequestHandler<GetPlatformKeysQuery, List<ApiKeyDto>>
{
    public async Task<List<ApiKeyDto>> Handle(GetPlatformKeysQuery request, CancellationToken cancellationToken)
    {
        var rows = await context.AiApiKeys.AsNoTracking()
            .Where(k => k.CustomerId == request.CustomerId)
            .OrderByDescending(k => k.CreatedAt)
            .Select(k => new { Key = k, WorkspaceExternalId = k.Workspace != null ? k.Workspace.ExternalId : null })
            .ToListAsync(cancellationToken);

        // KeyValue (the hash) is never returned.
        return rows.Select(r => PlatformKeyMapping.ToDto(r.Key, r.WorkspaceExternalId)).ToList();
    }
}

public class RevokePlatformKeyCommandHandler(AiApiContext context) : IRequestHandler<RevokePlatformKeyCommand, bool>
{
    public async Task<bool> Handle(RevokePlatformKeyCommand request, CancellationToken cancellationToken)
    {
        // A key of another customer is "not found", never "forbidden", so its id is not confirmed.
        var key = await context.AiApiKeys.FirstOrDefaultAsync(
            k => k.Id == request.KeyId && k.CustomerId == request.CustomerId, cancellationToken);

        if (key is null)
            return false;

        key.IsRevoked = true;
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }
}

public class GetWorkspaceUsageQueryHandler(AiApiContext context) : IRequestHandler<GetWorkspaceUsageQuery, List<WorkspaceUsageRowDto>>
{
    public async Task<List<WorkspaceUsageRowDto>> Handle(GetWorkspaceUsageQuery request, CancellationToken cancellationToken)
    {
        var query = context.UsageRecords.AsNoTracking()
            .Where(u => u.CustomerId == request.CustomerId);

        var filterWorkspaceId = request.WorkspaceId;

        if (!string.IsNullOrWhiteSpace(request.WorkspaceExternalId))
        {
            var external = WorkspaceExternalId.Normalize(request.WorkspaceExternalId);
            filterWorkspaceId = await context.Workspaces.AsNoTracking()
                .Where(w => w.CustomerId == request.CustomerId && w.ExternalId == external)
                .Select(w => (Guid?)w.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException("Workspace not found.");
        }

        if (filterWorkspaceId is { } workspaceId)
            query = query.Where(u => u.WorkspaceId == workspaceId);

        if (request.From is { } from)
            query = query.Where(u => u.CreatedAt >= from);

        if (request.To is { } to)
            query = query.Where(u => u.CreatedAt < to);

        switch ((request.GroupBy ?? "workspace").Trim().ToLowerInvariant())
        {
            case "workspace":
            {
                var rows = await query
                    .GroupBy(u => u.WorkspaceId)
                    .Select(g => new
                    {
                        WorkspaceId = g.Key,
                        Requests = g.Count(),
                        InputTokens = g.Sum(u => (long)u.InputTokens),
                        OutputTokens = g.Sum(u => (long)u.OutputTokens),
                        CostUsd = g.Sum(u => u.CostUsd),
                        ChargeToman = g.Sum(u => u.ChargeToman)
                    })
                    .ToListAsync(cancellationToken);

                var ids = rows.Where(r => r.WorkspaceId != null).Select(r => r.WorkspaceId!.Value).ToList();
                var names = await context.Workspaces.AsNoTracking()
                    .Where(w => ids.Contains(w.Id))
                    .Select(w => new { w.Id, w.ExternalId, w.Name })
                    .ToListAsync(cancellationToken);

                return rows
                    .Select(r =>
                    {
                        var n = names.FirstOrDefault(x => x.Id == r.WorkspaceId);
                        return new WorkspaceUsageRowDto
                        {
                            WorkspaceId = r.WorkspaceId,
                            ExternalId = n?.ExternalId,
                            Name = n?.Name,
                            Requests = r.Requests,
                            InputTokens = r.InputTokens,
                            OutputTokens = r.OutputTokens,
                            CostUsd = r.CostUsd,
                            ChargeToman = r.ChargeToman
                        };
                    })
                    .OrderByDescending(r => r.ChargeToman)
                    .ToList();
            }

            case "day":
            {
                var rows = await query
                    .GroupBy(u => u.CreatedAt.Date)
                    .Select(g => new
                    {
                        Day = g.Key,
                        Requests = g.Count(),
                        InputTokens = g.Sum(u => (long)u.InputTokens),
                        OutputTokens = g.Sum(u => (long)u.OutputTokens),
                        CostUsd = g.Sum(u => u.CostUsd),
                        ChargeToman = g.Sum(u => u.ChargeToman)
                    })
                    .OrderBy(r => r.Day)
                    .ToListAsync(cancellationToken);

                return rows.Select(r => new WorkspaceUsageRowDto
                {
                    Day = r.Day.ToString("yyyy-MM-dd"),
                    Requests = r.Requests,
                    InputTokens = r.InputTokens,
                    OutputTokens = r.OutputTokens,
                    CostUsd = r.CostUsd,
                    ChargeToman = r.ChargeToman
                }).ToList();
            }

            case "feature":
            {
                var rows = await query
                    .GroupBy(u => u.Feature)
                    .Select(g => new
                    {
                        Feature = g.Key,
                        Requests = g.Count(),
                        InputTokens = g.Sum(u => (long)u.InputTokens),
                        OutputTokens = g.Sum(u => (long)u.OutputTokens),
                        CostUsd = g.Sum(u => u.CostUsd),
                        ChargeToman = g.Sum(u => u.ChargeToman)
                    })
                    .ToListAsync(cancellationToken);

                return rows.Select(r => new WorkspaceUsageRowDto
                {
                    Feature = r.Feature,
                    Requests = r.Requests,
                    InputTokens = r.InputTokens,
                    OutputTokens = r.OutputTokens,
                    CostUsd = r.CostUsd,
                    ChargeToman = r.ChargeToman
                }).OrderByDescending(r => r.ChargeToman).ToList();
            }

            default:
                throw new BadRequestException("groupBy must be workspace, day or feature.");
        }
    }
}
