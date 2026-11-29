namespace SiloAI.Application.Shared.Features;

public class WorkspaceDto
{
    public Guid Id { get; set; }
    public int? CustomerId { get; set; }
    public string? CustomerName { get; set; }
    public string ExternalId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Status { get; set; } = WorkspaceStatus.Active;
    public int? MaxDocuments { get; set; }
    public int? MaxStorageMb { get; set; }
    public int? MaxRequestsPerDay { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Filled by the list and detail queries.</summary>
    public int DocumentCount { get; set; }
    public long StorageBytes { get; set; }
    public int RequestsToday { get; set; }
    public decimal ChargeTomanThisMonth { get; set; }
}

public class WorkspaceUsageRowDto
{
    public Guid? WorkspaceId { get; set; }
    public string? ExternalId { get; set; }
    public string? Name { get; set; }
    public string? Day { get; set; }
    public UsageFeature? Feature { get; set; }
    public int Requests { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public decimal CostUsd { get; set; }
    public decimal ChargeToman { get; set; }
}

/// <summary>Body of "create workspace" (platform API and admin UI).</summary>
public class CreateWorkspaceRequest
{
    [Required]
    public string ExternalId { get; set; } = string.Empty;

    public string? Name { get; set; }
    public int? MaxDocuments { get; set; }
    public int? MaxStorageMb { get; set; }
    public int? MaxRequestsPerDay { get; set; }
}

public class UpdateWorkspaceRequest
{
    public string? Name { get; set; }
    public int? MaxDocuments { get; set; }
    public int? MaxStorageMb { get; set; }
    public int? MaxRequestsPerDay { get; set; }
}

/// <summary>Body of "issue a Runtime key" (platform API) — the customer comes from the caller's key.</summary>
public class IssueRuntimeKeyRequest
{
    [Required]
    public string Label { get; set; } = string.Empty;

    [Required]
    public DateTime ExpiresAt { get; set; }

    /// <summary>CustomerWide (default) or WorkspaceBound.</summary>
    public ApiKeyScope Scope { get; set; } = ApiKeyScope.CustomerWide;

    /// <summary>Required for WorkspaceBound: the platform's external id of the workspace.</summary>
    public string? WorkspaceExternalId { get; set; }

    public bool AutoCreateWorkspaces { get; set; }
    public int? RateLimitPerMinute { get; set; }
}

/// <summary>Body of "create key" in the admin UI (any kind, any customer).</summary>
public class CreatePlatformKeyRequest : IssueRuntimeKeyRequest
{
    public int CustomerId { get; set; }
    public ApiKeyKind Kind { get; set; } = ApiKeyKind.Runtime;
}
