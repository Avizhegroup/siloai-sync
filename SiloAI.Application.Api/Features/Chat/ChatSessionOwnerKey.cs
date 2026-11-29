namespace SiloAI.Application.Api.Features;

/// <summary>
/// Builds a stable owner key used to scope <see cref="AiChatSession"/> rows to the
/// authenticated caller, so a conversationId cannot be used to access another
/// customer's/user's conversation.
/// </summary>
internal static class ChatSessionOwnerKey
{
    public static string ForCustomer(int? customerId) =>
        customerId.HasValue ? $"customer:{customerId.Value}" : "anonymous";

    public static string ForOwnerId(string? ownerId) =>
        string.IsNullOrWhiteSpace(ownerId) ? "anonymous" : $"owner:{ownerId}";
}

/// <summary>Who may continue an existing conversation (pure, unit-tested).</summary>
public static class ChatSessionAccess
{
    /// <summary>
    /// Tenant callers (platform workspaces) may only continue a conversation of their own workspace
    /// that they own. Non-tenant callers (admin users, legacy keys) are not restricted here, exactly as before.
    /// </summary>
    public static bool MayContinue(
        bool callerIsTenant, Guid callerWorkspaceId, Guid sessionWorkspaceId, string callerOwnerKey, string sessionOwnerKey)
    {
        if (!callerIsTenant)
            return true;

        return callerWorkspaceId == sessionWorkspaceId
            && string.Equals(callerOwnerKey, sessionOwnerKey, StringComparison.Ordinal);
    }
}
