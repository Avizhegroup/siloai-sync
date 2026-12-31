namespace SiloAI.Application.Api.Features;

public class GetRetrievalGateSettingsQueryHandler(AiApiContext context)
    : IRequestHandler<GetRetrievalGateSettingsQuery, List<RetrievalGateSettingDto>>
{
    public Task<List<RetrievalGateSettingDto>> Handle(GetRetrievalGateSettingsQuery request, CancellationToken cancellationToken)
        => context.RagRetrievalGateSettings.AsNoTracking()
            .OrderBy(s => s.WorkspaceId != null)
            .ThenBy(s => s.Workspace!.Name)
            .Select(s => new RetrievalGateSettingDto
            {
                Id = s.Id,
                WorkspaceId = s.WorkspaceId,
                WorkspaceName = s.Workspace!.Name,
                IsEnabled = s.IsEnabled,
                SkipThreshold = s.SkipThreshold,
                KnowledgeScope = s.KnowledgeScope,
                UpdatedAt = s.UpdatedAt
            })
            .ToListAsync(cancellationToken);
}

public class SaveRetrievalGateSettingCommandHandler(AiApiContext context)
    : IRequestHandler<SaveRetrievalGateSettingCommand, RetrievalGateSettingDto>
{
    public async Task<RetrievalGateSettingDto> Handle(SaveRetrievalGateSettingCommand request, CancellationToken cancellationToken)
    {
        var invalid = RetrievalGateRules.Validate(request.SkipThreshold, request.KnowledgeScope);

        if (invalid is not null)
            throw new BadRequestException(invalid);

        if (request.WorkspaceId is { } id && !await context.Workspaces.AnyAsync(w => w.Id == id, cancellationToken))
            throw new BadRequestException("فضای کار یافت نشد.");

        var setting = await context.RagRetrievalGateSettings
            .FirstOrDefaultAsync(s => s.WorkspaceId == request.WorkspaceId, cancellationToken);

        if (setting is null)
        {
            setting = new RagRetrievalGateSetting { WorkspaceId = request.WorkspaceId };
            context.RagRetrievalGateSettings.Add(setting);
        }

        setting.IsEnabled = request.IsEnabled;
        setting.SkipThreshold = request.SkipThreshold;
        setting.KnowledgeScope = string.IsNullOrWhiteSpace(request.KnowledgeScope) ? null : request.KnowledgeScope.Trim();
        setting.UpdatedAt = DateTime.Now;

        await context.SaveChangesAsync(cancellationToken);

        return new RetrievalGateSettingDto
        {
            Id = setting.Id,
            WorkspaceId = setting.WorkspaceId,
            IsEnabled = setting.IsEnabled,
            SkipThreshold = setting.SkipThreshold,
            KnowledgeScope = setting.KnowledgeScope,
            UpdatedAt = setting.UpdatedAt
        };
    }
}

public class DeleteRetrievalGateSettingCommandHandler(AiApiContext context)
    : IRequestHandler<DeleteRetrievalGateSettingCommand, bool>
{
    public async Task<bool> Handle(DeleteRetrievalGateSettingCommand request, CancellationToken cancellationToken)
    {
        var setting = await context.RagRetrievalGateSettings.FindAsync([request.Id], cancellationToken);

        if (setting is null)
            return false;

        context.RagRetrievalGateSettings.Remove(setting);
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }
}

public class GetRetrievalGateReportQueryHandler(AiApiContext context)
    : IRequestHandler<GetRetrievalGateReportQuery, RetrievalGateReportDto>
{
    public async Task<RetrievalGateReportDto> Handle(GetRetrievalGateReportQuery request, CancellationToken cancellationToken)
    {
        var since = DateTime.Now.AddDays(-Math.Clamp(request.Days, 1, 365));

        var logs = context.RagRetrievalGateLogs.AsNoTracking().Where(l => l.CreatedAt >= since);

        if (request.WorkspaceId is { } workspaceId)
            logs = logs.Where(l => l.WorkspaceId == workspaceId);

        var totals = await logs
            .GroupBy(l => l.Outcome)
            .Select(g => new { Outcome = g.Key, Count = g.Count(), Charge = g.Sum(l => l.ChargeToman) })
            .ToListAsync(cancellationToken);

        int Count(RetrievalGateOutcome outcome) => totals.FirstOrDefault(t => t.Outcome == outcome)?.Count ?? 0;

        return new RetrievalGateReportDto
        {
            Searched = Count(RetrievalGateOutcome.Searched),
            Skipped = Count(RetrievalGateOutcome.Skipped),
            Failed = Count(RetrievalGateOutcome.Failed),
            ChargeToman = totals.Sum(t => t.Charge),
            Recent = await logs
                .OrderByDescending(l => l.CreatedAt)
                .Take(200)
                .Select(l => new RetrievalGateLogDto
                {
                    Id = l.Id,
                    WorkspaceName = l.Workspace!.Name,
                    CustomerId = l.CustomerId,
                    CustomerName = l.Customer!.Name,
                    Score = l.Score,
                    Threshold = l.Threshold,
                    Outcome = (int)l.Outcome,
                    DurationMs = l.DurationMs,
                    ChargeToman = l.ChargeToman,
                    CreatedAt = l.CreatedAt
                })
                .ToListAsync(cancellationToken)
        };
    }
}
