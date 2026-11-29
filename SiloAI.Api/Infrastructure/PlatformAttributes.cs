namespace SiloAI.Api.Infrastructure;

/// <summary>The endpoint may be called with a Management API key (everything else needs a Runtime key).</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowManagementKeyAttribute : Attribute;

/// <summary>The endpoint can only be called with a Management API key that belongs to a customer.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireManagementKeyAttribute : Attribute;

/// <summary>
/// Document / instruction endpoints: allowed for admin users and for Runtime keys that are scoped
/// to a workspace — not for legacy keys, which keep working only on what they could use before.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireWorkspaceDataAccessAttribute : Attribute;

/// <summary>POST calls to this endpoint count against the workspace's requests-per-day limit.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class CountsAsWorkspaceRequestAttribute : Attribute;
