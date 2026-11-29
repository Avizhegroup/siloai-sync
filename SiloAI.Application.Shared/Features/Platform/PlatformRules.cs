using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.RegularExpressions;

namespace SiloAI.Application.Shared.Features;

/// <summary>Header names of the platform API.</summary>
public static class PlatformHeaders
{
    /// <summary>
    /// CustomerWide keys: the platform's own id of the end user (workspace external id).
    /// Admin (JWT) users: the internal workspace id (a GUID) to act on.
    /// </summary>
    public const string WorkspaceId = "X-Workspace-Id";
}

/// <summary>Claim names added by API-key authentication and by workspace resolution.</summary>
public static class PlatformClaims
{
    public const string KeyId = "KeyId";
    public const string KeyKind = "KeyKind";
    public const string KeyScope = "KeyScope";
    public const string BoundWorkspaceId = "BoundWorkspaceId";
    public const string AutoCreateWorkspaces = "AutoCreateWorkspaces";
    public const string RateLimitPerMinute = "RateLimitPerMinute";

    /// <summary>Set by workspace resolution (never trusted from the client).</summary>
    public const string ResolvedWorkspaceId = "ResolvedWorkspaceId";
}

/// <summary>The API-key facts that decide how a request's workspace is resolved and what it may call.</summary>
public sealed record CallerKey(
    int KeyId,
    ApiKeyKind Kind,
    ApiKeyScope Scope,
    int? CustomerId,
    Guid? BoundWorkspaceId,
    bool AutoCreateWorkspaces,
    int? RateLimitPerMinute)
{
    /// <summary>Reads the key facts from claims; null when the caller is not an API key (admin / customer JWT).</summary>
    public static CallerKey? FromClaims(ClaimsPrincipal? principal)
    {
        if (principal is null)
            return null;

        string? Get(string type) => principal.Claims.FirstOrDefault(c => c.Type == type)?.Value;

        if (!Enum.TryParse<ApiKeyKind>(Get(PlatformClaims.KeyKind), out var kind))
            return null;

        Enum.TryParse<ApiKeyScope>(Get(PlatformClaims.KeyScope), out var scope);

        int? customerId = int.TryParse(Get(CallerIdentityClaimNames.CustomerId), out var cid) ? cid : null;
        Guid? bound = Guid.TryParse(Get(PlatformClaims.BoundWorkspaceId), out var wid) ? wid : null;
        int? rate = int.TryParse(Get(PlatformClaims.RateLimitPerMinute), out var r) && r > 0 ? r : null;
        var keyId = int.TryParse(Get(PlatformClaims.KeyId), out var kid) ? kid : 0;
        var auto = string.Equals(Get(PlatformClaims.AutoCreateWorkspaces), "true", StringComparison.OrdinalIgnoreCase);

        return new CallerKey(keyId, kind, scope, customerId, bound, auto, rate);
    }
}

internal static class CallerIdentityClaimNames
{
    public const string CustomerId = "CustomerId";
}

/// <summary>Validation of the platform's own user id.</summary>
public static class WorkspaceExternalId
{
    private static readonly Regex Allowed = new(@"^[A-Za-z0-9_.:@\-]+$", RegexOptions.Compiled);

    public static string Normalize(string? value) => (value ?? string.Empty).Trim();

    /// <summary>Returns an error message, or null when the id is acceptable.</summary>
    public static string? Validate(string? value)
    {
        var id = Normalize(value);

        if (id.Length == 0)
            return "Workspace id is required.";

        if (id.Length > WorkspaceDefaults.ExternalIdMaxLength)
            return $"Workspace id must be at most {WorkspaceDefaults.ExternalIdMaxLength} characters.";

        if (!Allowed.IsMatch(id))
            return "Workspace id may only contain letters, digits and the characters _ . : @ -";

        if (string.Equals(id, WorkspaceDefaults.GlobalExternalId, StringComparison.OrdinalIgnoreCase))
            return $"Workspace id '{WorkspaceDefaults.GlobalExternalId}' is reserved.";

        return null;
    }
}

public enum WorkspaceResolutionKind
{
    /// <summary>The built-in global workspace (admin users and Legacy keys: behavior before workspaces existed).</summary>
    Global,

    /// <summary>The key's own workspace (the header, if sent, must name it).</summary>
    Bound,

    /// <summary>Look up (or auto-create) by the platform's external id within the key's customer.</summary>
    ByExternalId,

    /// <summary>Admin user naming a workspace by its internal id.</summary>
    ByInternalId,

    Reject
}

public sealed record WorkspaceResolutionPlan(
    WorkspaceResolutionKind Kind,
    Guid? WorkspaceId = null,
    string? ExternalId = null,
    bool AutoCreate = false,
    int? CustomerId = null,
    int ErrorStatus = 0,
    string? Error = null);

/// <summary>
/// Pure rules for turning (who called, what header) into "which workspace". No database here, so
/// every branch is unit-tested; the resolver service only executes the plan.
/// </summary>
public static class WorkspaceResolutionRules
{
    public static WorkspaceResolutionPlan Decide(CallerKey? key, string? headerValue)
    {
        var header = string.IsNullOrWhiteSpace(headerValue) ? null : headerValue.Trim();

        // Not an API key: an admin (or customer token). Admins may pick a workspace by internal id.
        if (key is null)
        {
            if (header is null)
                return new(WorkspaceResolutionKind.Global);

            return Guid.TryParse(header, out var id)
                ? new(WorkspaceResolutionKind.ByInternalId, WorkspaceId: id)
                : new(WorkspaceResolutionKind.Reject, ErrorStatus: 400,
                    Error: $"{PlatformHeaders.WorkspaceId} must be a workspace id (GUID).");
        }

        switch (key.Scope)
        {
            case ApiKeyScope.Legacy:
                return new(WorkspaceResolutionKind.Global);

            case ApiKeyScope.WorkspaceBound:
                return key.BoundWorkspaceId is { } bound
                    ? new(WorkspaceResolutionKind.Bound, WorkspaceId: bound, ExternalId: header, CustomerId: key.CustomerId)
                    : new(WorkspaceResolutionKind.Reject, ErrorStatus: 403, Error: "This API key is not bound to a workspace.");

            case ApiKeyScope.CustomerWide:
                if (key.CustomerId is null)
                    return new(WorkspaceResolutionKind.Reject, ErrorStatus: 403, Error: "This API key has no customer.");

                if (header is null)
                    return new(WorkspaceResolutionKind.Reject, ErrorStatus: 400,
                        Error: $"The {PlatformHeaders.WorkspaceId} header is required for this API key.");

                var invalid = WorkspaceExternalId.Validate(header);
                if (invalid is not null)
                    return new(WorkspaceResolutionKind.Reject, ErrorStatus: 400, Error: invalid);

                return new(WorkspaceResolutionKind.ByExternalId, ExternalId: header,
                    AutoCreate: key.AutoCreateWorkspaces, CustomerId: key.CustomerId);

            default:
                return new(WorkspaceResolutionKind.Reject, ErrorStatus: 403, Error: "Unknown API key scope.");
        }
    }

    /// <summary>Null when the workspace may be used; otherwise the HTTP status and message to answer with.</summary>
    public static (int Status, string Message)? CheckStatus(string status)
    {
        return status switch
        {
            WorkspaceStatus.Active => null,
            WorkspaceStatus.Suspended => (403, "This workspace is suspended."),
            _ => (404, "Workspace not found.")
        };
    }
}

/// <summary>Which key kinds may call which endpoints (pure).</summary>
public static class PlatformAccessRules
{
    /// <summary>A Management key may only call endpoints that explicitly allow it; everything else needs a Runtime key.</summary>
    public static bool MayCall(CallerKey? key, bool endpointAllowsManagementKey)
        => key is null || key.Kind != ApiKeyKind.Management || endpointAllowsManagementKey;

    /// <summary>Document and instruction endpoints: admin users, or a Runtime key that is workspace-scoped.</summary>
    public static bool MayUseWorkspaceData(CallerKey? key)
        => key is null || (key.Kind == ApiKeyKind.Runtime && key.Scope != ApiKeyScope.Legacy);

    /// <summary>Workspace and key management endpoints: only a Management key that belongs to a customer.</summary>
    public static bool IsManagementKey(CallerKey? key)
        => key is { Kind: ApiKeyKind.Management, CustomerId: not null };
}

public sealed record EffectiveWorkspaceLimits(int? MaxDocuments, int? MaxStorageMb, int? MaxRequestsPerDay);

public sealed record LimitViolation(string Code, string Message);

/// <summary>Per-workspace limits: the workspace's own value wins, otherwise the customer default; null = unlimited.</summary>
public static class WorkspaceLimitRules
{
    public const string DocumentLimit = "workspace_document_limit";
    public const string StorageLimit = "workspace_storage_limit";
    public const string DailyRequestLimit = "workspace_daily_request_limit";

    public static EffectiveWorkspaceLimits Effective(
        int? workspaceDocs, int? workspaceMb, int? workspaceRequests,
        int? customerDocs, int? customerMb, int? customerRequests)
        => new(workspaceDocs ?? customerDocs, workspaceMb ?? customerMb, workspaceRequests ?? customerRequests);

    /// <param name="countsAsNewDocument">false for a rebuild of an existing document: only the added bytes count.</param>
    public static LimitViolation? CheckUpload(
        EffectiveWorkspaceLimits limits, int currentDocuments, long currentBytes, long newBytes, bool countsAsNewDocument = true)
    {
        if (countsAsNewDocument && limits.MaxDocuments is { } maxDocs && currentDocuments + 1 > maxDocs)
            return new(DocumentLimit, $"This workspace is limited to {maxDocs} documents.");

        if (limits.MaxStorageMb is { } maxMb && currentBytes + newBytes > maxMb * 1024L * 1024L)
            return new(StorageLimit, $"This workspace is limited to {maxMb} MB of documents.");

        return null;
    }

    public static LimitViolation? CheckRequest(EffectiveWorkspaceLimits limits, int requestsToday)
    {
        if (limits.MaxRequestsPerDay is { } max && requestsToday >= max)
            return new(DailyRequestLimit, $"This workspace reached its limit of {max} requests per day.");

        return null;
    }
}

/// <summary>Fixed-window (one minute) per-key rate limiter. Counters live in memory of the instance.</summary>
public sealed class KeyRateLimiter
{
    private readonly object _gate = new();
    private readonly Dictionary<int, (long Minute, int Count)> _windows = new();

    /// <summary>True when the call is allowed (and counted); false when the key exceeded its per-minute limit.</summary>
    public bool TryAcquire(int keyId, int? limitPerMinute, DateTime utcNow)
    {
        if (limitPerMinute is not > 0)
            return true;

        var minute = utcNow.Ticks / TimeSpan.TicksPerMinute;

        lock (_gate)
        {
            if (_windows.TryGetValue(keyId, out var w) && w.Minute == minute)
            {
                if (w.Count >= limitPerMinute)
                    return false;

                _windows[keyId] = (minute, w.Count + 1);
                return true;
            }

            _windows[keyId] = (minute, 1);
            return true;
        }
    }
}
