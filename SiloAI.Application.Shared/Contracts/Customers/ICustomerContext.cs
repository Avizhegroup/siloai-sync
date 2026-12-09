using System.Security.Claims;

namespace SiloAI.Application.Shared.Contracts.Customers;

/// <summary>
/// The single place that answers "who is calling": which customer (if any), the conversation-owner
/// key and the display name. Controllers, handlers and middleware use this instead of each parsing
/// claims on their own. A caller with no customer id is an admin (JWT) and is not metered.
/// </summary>
public interface ICustomerContext
{
    int? CustomerId { get; }
    string OwnerId { get; }
    string Username { get; }

    /// <summary>
    /// The customer whose data this request works on: the API key's customer, or, for an admin, the
    /// customer chosen in the admin panel (null = none chosen). Never taken from a request body.
    /// </summary>
    int? DataCustomerId => CustomerId;

    /// <summary>
    /// The related account (an end user of the customer's own platform) this request is for; null =
    /// none, which means the customer's shared data only. Set from the X-Related-Account-Id header.
    /// </summary>
    Guid? RelatedAccountId => null;

    /// <summary>
    /// The workspace of <see cref="DataCustomerId"/> (null when there is no customer). Resolved from
    /// the database by the related-account filter, never taken from the client.
    /// </summary>
    int? WorkspaceId => null;

    /// <summary>An admin user (JWT), as opposed to a customer's API key.</summary>
    bool IsAdmin => !CustomerId.HasValue;

    /// <summary>What this request may see and change in the RAG data (see <see cref="DataScope"/>).</summary>
    DataScope DataScope => new(DataCustomerId, RelatedAccountId, IsAdmin, WorkspaceId);

    /// <summary>True when the caller is a customer (API key / customer token) rather than an admin.</summary>
    bool IsCustomer => CustomerId.HasValue;
}

/// <summary>A request whose <c>CustomerId</c> is filled in from the authenticated caller, never from the client.</summary>
public interface ICustomerBound
{
    int? CustomerId { get; set; }
}

/// <summary>A request whose conversation-owner key is filled in from the authenticated caller.</summary>
public interface IOwnerBound
{
    // Nullable on purpose: the value is filled by the pipeline after model binding, so MVC must
    // not demand it from the client body.
    string? OwnerId { get; set; }
}

/// <summary>A request whose username is filled in from the authenticated caller.</summary>
public interface IUsernameBound
{
    string? Username { get; set; }
}

/// <summary>
/// Pure claim parsing behind <see cref="ICustomerContext"/> (no HTTP dependency, so it is unit
/// testable). This is the only implementation of these rules in the code base.
/// </summary>
public sealed record CallerIdentity(
    int? CustomerId,
    string OwnerId,
    string Username,
    Guid? RelatedAccountId = null,
    int? DataCustomerId = null,
    bool IsAdmin = true,
    int? WorkspaceId = null)
{
    public const string CustomerIdClaim = "CustomerId";

    public static readonly CallerIdentity Anonymous = new(null, string.Empty, string.Empty);

    public static CallerIdentity FromClaims(ClaimsPrincipal? principal)
    {
        if (principal is null)
            return Anonymous;

        var customerClaim = principal.Claims.FirstOrDefault(c => c.Type == CustomerIdClaim)?.Value;
        int? customerId = int.TryParse(customerClaim, out var id) ? id : null;

        var username = principal.Identity?.Name ?? string.Empty;

        string ownerId;
        if (!string.IsNullOrWhiteSpace(customerClaim))
            ownerId = $"customer:{customerClaim}";
        else if (principal.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value is { Length: > 0 } userId)
            ownerId = $"user:{userId}";
        else
            ownerId = username;

        // Written by the related-account filter after authentication (never taken from the client directly).
        string? Claim(string type) => principal.Claims.FirstOrDefault(c => c.Type == type)?.Value;

        Guid? relatedAccountId = Guid.TryParse(Claim(RelatedAccountClaims.ResolvedRelatedAccountId), out var resolved) && resolved != Guid.Empty
            ? resolved
            : null;

        var isApiKey = !string.IsNullOrEmpty(Claim(RelatedAccountClaims.KeyId));

        // A customer's key works on its own customer; an admin works on the customer they picked (if any).
        int? dataCustomerId = customerId
            ?? (!isApiKey && int.TryParse(Claim(RelatedAccountClaims.SelectedCustomerId), out var selected) ? selected : null);

        var isAdmin = !customerId.HasValue && !isApiKey;

        int? workspaceId = int.TryParse(Claim(RelatedAccountClaims.ResolvedWorkspaceId), out var ws) && ws > 0 ? ws : null;

        // A customer's conversations are owned per (customer, related account), so two users of one
        // platform never share a conversation owner.
        if (customerId.HasValue && relatedAccountId.HasValue)
            ownerId = $"customer:{customerId.Value}:acct:{relatedAccountId.Value:N}";

        return new CallerIdentity(customerId, ownerId, username, relatedAccountId, dataCustomerId, isAdmin, workspaceId);
    }
}

/// <summary>Stamps the authenticated caller onto a request (pure, so it is unit-tested directly).</summary>
public static class CallerStamp
{
    public static void Apply(object request, ICustomerContext caller)
    {
        if (request is ICustomerBound customerBound) customerBound.CustomerId = caller.CustomerId;
        if (request is IOwnerBound ownerBound) ownerBound.OwnerId = caller.OwnerId;
        if (request is IUsernameBound usernameBound) usernameBound.Username = caller.Username;
    }
}
