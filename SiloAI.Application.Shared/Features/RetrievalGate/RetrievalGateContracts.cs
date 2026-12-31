namespace SiloAI.Application.Shared.Features;

public class RetrievalGateSettingDto
{
    public int Id { get; set; }
    public int? WorkspaceId { get; set; }
    public string? WorkspaceName { get; set; }
    public bool IsEnabled { get; set; }
    public double SkipThreshold { get; set; }
    public string? KnowledgeScope { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class RetrievalGateLogDto
{
    public Guid Id { get; set; }
    public string? WorkspaceName { get; set; }
    public int? CustomerId { get; set; }
    public string? CustomerName { get; set; }
    public double? Score { get; set; }
    public double Threshold { get; set; }

    /// <summary>1 searched, 2 skipped, 3 failed.</summary>
    public int Outcome { get; set; }

    public int DurationMs { get; set; }
    public decimal ChargeToman { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class RetrievalGateReportDto
{
    public int Searched { get; set; }
    public int Skipped { get; set; }
    public int Failed { get; set; }
    public decimal ChargeToman { get; set; }
    public List<RetrievalGateLogDto> Recent { get; set; } = [];
}

public class GetRetrievalGateSettingsQuery : IRequest<List<RetrievalGateSettingDto>>
{
}

public class GetRetrievalGateReportQuery : IRequest<RetrievalGateReportDto>
{
    public int? WorkspaceId { get; set; }
    public int Days { get; set; } = 30;
}

/// <summary>Creates or replaces the settings of one workspace, or the default when WorkspaceId is null.</summary>
public class SaveRetrievalGateSettingCommand : IRequest<RetrievalGateSettingDto>
{
    public int? WorkspaceId { get; set; }
    public bool IsEnabled { get; set; }
    public double SkipThreshold { get; set; } = RetrievalGateRules.DefaultThreshold;
    public string? KnowledgeScope { get; set; }
}

public class DeleteRetrievalGateSettingCommand : IRequest<bool>
{
    public int Id { get; set; }
}
