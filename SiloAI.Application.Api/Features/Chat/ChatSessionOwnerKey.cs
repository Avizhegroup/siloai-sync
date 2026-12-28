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
    /// Admin users are not restricted here, exactly as before. An API-key caller works on one related
    /// account (or none): it may only continue conversations of that same account, and a related
    /// account additionally only the ones it owns, so one end user can never continue another's.
    /// </summary>
    public static bool MayContinue(
        bool callerIsAdmin, Guid? callerRelatedAccountId, Guid? sessionRelatedAccountId, string callerOwnerKey, string sessionOwnerKey)
    {
        if (callerIsAdmin)
            return true;

        if (callerRelatedAccountId != sessionRelatedAccountId)
            return false;

        return callerRelatedAccountId is null
            || string.Equals(callerOwnerKey, sessionOwnerKey, StringComparison.Ordinal);
    }
}
