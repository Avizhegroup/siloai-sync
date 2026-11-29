namespace SiloAI.Application.Shared.Features;

// All commands here carry an explicit CustomerId that the controller sets: from the Management key
// for the platform API, from the route for the admin UI. (ICustomerBound would overwrite it with
// null for admin users, so it is deliberately not used.)

public class CreateWorkspaceCommand : IRequest<WorkspaceDto>
{
    public int CustomerId { get; set; }
    public CreateWorkspaceRequest Body { get; set; } = new();
}

public class UpdateWorkspaceCommand : IRequest<WorkspaceDto?>
{
    public int CustomerId { get; set; }
    public string ExternalId { get; set; } = string.Empty;
    public UpdateWorkspaceRequest Body { get; set; } = new();
}

public class SetWorkspaceStatusCommand : IRequest<WorkspaceDto?>
{
    public int CustomerId { get; set; }
    public string ExternalId { get; set; } = string.Empty;

    /// <summary>true = suspend, false = resume.</summary>
    public bool Suspend { get; set; }
}

/// <summary>Marks the workspace Deleting (blocks all access at once) and removes its data.</summary>
public class DeleteWorkspaceCommand : IRequest<bool>
{
    public int CustomerId { get; set; }
    public string ExternalId { get; set; } = string.Empty;
}

public class GetWorkspacesQuery : IRequest<List<WorkspaceDto>>
{
    /// <summary>Null = every customer's workspaces (admin only; the built-in global workspace is never listed).</summary>
    public int? CustomerId { get; set; }
    public string? Status { get; set; }
    public string? Search { get; set; }
}

public class GetWorkspaceQuery : IRequest<WorkspaceDto?>
{
    public int CustomerId { get; set; }
    public string ExternalId { get; set; } = string.Empty;
}

public class IssuePlatformKeyCommand : IRequest<ApiKeyDto>
{
    public int CustomerId { get; set; }
    public ApiKeyKind Kind { get; set; } = ApiKeyKind.Runtime;
    public IssueRuntimeKeyRequest Body { get; set; } = new();
}

public class GetPlatformKeysQuery : IRequest<List<ApiKeyDto>>
{
    public int CustomerId { get; set; }
}

/// <summary>Revokes a key, but only when it belongs to <see cref="CustomerId"/>.</summary>
public class RevokePlatformKeyCommand : IRequest<bool>
{
    public int CustomerId { get; set; }
    public int KeyId { get; set; }
}

/// <summary>Usage grouped by "workspace", "day" or "feature". WorkspaceId (internal) limits it to one workspace.</summary>
public class GetWorkspaceUsageQuery : IRequest<List<WorkspaceUsageRowDto>>
{
    public int CustomerId { get; set; }
    public Guid? WorkspaceId { get; set; }

    /// <summary>The platform's own workspace id; looked up within the customer (404 when unknown).</summary>
    public string? WorkspaceExternalId { get; set; }

    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string GroupBy { get; set; } = "workspace";
}

/// <summary>Chat/usage-bound defaults the admin UI edits for a customer (platform limits).</summary>
public class UpdateCustomerWorkspaceDefaultsCommand : IRequest<bool>
{
    public int CustomerId { get; set; }
    public int? DefaultMaxDocumentsPerWorkspace { get; set; }
    public int? DefaultMaxStorageMbPerWorkspace { get; set; }
    public int? DefaultMaxRequestsPerWorkspacePerDay { get; set; }
}
