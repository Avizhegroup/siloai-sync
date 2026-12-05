using SiloAI.Application.Shared;
using SiloAI.Domains;
using System.Linq.Expressions;
using System.Security.Claims;
using System.Text.RegularExpressions;

namespace SiloAI.Application.Shared.Features;

/// <summary>Header names a platform (or the admin panel) sends to say whose data a request is about.</summary>
public static class RelatedAccountHeaders
{
    /// <summary>
    /// The platform's own id for its end user (any string it uses, for example its user id). Optional:
    /// without it a request works on the customer's shared data only. The related account is created
    /// the first time an id is seen; SiloAI does not manage related accounts.
    /// </summary>
    public const string RelatedAccountId = "X-Related-Account-Id";

    /// <summary>
    /// Admin panel only: the customer an admin works on behalf of. API-key callers never choose
    /// their customer: it always comes from the key.
    /// </summary>
    public const string CustomerId = "X-Customer-Id";
}

/// <summary>Claim names written by authentication and by the related-account filter.</summary>
public static class RelatedAccountClaims
{
    public const string KeyId = "KeyId";

    /// <summary>Admin only: the customer chosen with <see cref="RelatedAccountHeaders.CustomerId"/> (verified to exist).</summary>
    public const string SelectedCustomerId = "SelectedCustomerId";

    public const string ResolvedRelatedAccountId = "ResolvedRelatedAccountId";
}

/// <summary>The facts about the API key of a request (null for admin / JWT callers).</summary>
public sealed record CallerKey(int KeyId, int? CustomerId)
{
    public static CallerKey? FromClaims(ClaimsPrincipal? principal)
    {
        if (principal is null)
            return null;

        string? Get(string type) => principal.Claims.FirstOrDefault(c => c.Type == type)?.Value;

        if (!int.TryParse(Get(RelatedAccountClaims.KeyId), out var keyId))
            return null;

        int? customerId = int.TryParse(Get("CustomerId"), out var cid) ? cid : null;

        return new CallerKey(keyId, customerId);
    }
}

public static class RelatedAccountExternalId
{
    private static readonly Regex Allowed = new(@"^[A-Za-z0-9_.:@\-]+$", RegexOptions.Compiled);

    public static string Normalize(string? value) => (value ?? string.Empty).Trim();

    /// <summary>Returns an error message, or null when the id is acceptable.</summary>
    public static string? Validate(string? value)
    {
        var id = Normalize(value);

        if (id.Length == 0)
            return "Related account id is required.";

        if (id.Length > CustomerRelatedAccountDefaults.ExternalIdMaxLength)
            return $"Related account id must be at most {CustomerRelatedAccountDefaults.ExternalIdMaxLength} characters.";

        if (!Allowed.IsMatch(id))
            return "Related account id may only contain letters, digits and the characters _ . : @ -";

        return null;
    }
}

public enum RelatedAccountResolutionKind
{
    /// <summary>No related account: the request works on the customer's shared data (or, for an admin without a customer, on everything).</summary>
    None,

    /// <summary>Look up, or create on first use, the related account with this external id inside <see cref="RelatedAccountResolutionPlan.CustomerId"/>.</summary>
    ByExternalId,

    Reject
}

public sealed record RelatedAccountResolutionPlan(
    RelatedAccountResolutionKind Kind,
    int? CustomerId = null,
    string? ExternalId = null,
    int ErrorStatus = 0,
    string? Error = null);

/// <summary>
/// Pure rules for turning (who called, which headers) into "which customer and related account".
/// No database here, so every branch is unit-tested; the resolver service only executes the plan.
/// </summary>
public static class RelatedAccountResolutionRules
{
    public static RelatedAccountResolutionPlan Decide(CallerKey? key, string? customerHeader, string? accountHeader)
    {
        var account = string.IsNullOrWhiteSpace(accountHeader) ? null : accountHeader.Trim();

        // API-key caller: the customer is the key's customer; the customer header is never trusted.
        if (key is not null)
        {
            if (account is null)
                return new(RelatedAccountResolutionKind.None, key.CustomerId);

            if (key.CustomerId is null)
                return Reject(400, "This API key has no customer, so it cannot use related accounts.");

            return Validated(key.CustomerId, account);
        }

        // Admin caller: may pick the customer (and then a related account) to work on behalf of.
        var customer = string.IsNullOrWhiteSpace(customerHeader) ? null : customerHeader.Trim();

        if (customer is null)
        {
            return account is null
                ? new(RelatedAccountResolutionKind.None)
                : Reject(400, $"The {RelatedAccountHeaders.CustomerId} header is required together with {RelatedAccountHeaders.RelatedAccountId}.");
        }

        if (!int.TryParse(customer, out var customerId) || customerId <= 0)
            return Reject(400, $"{RelatedAccountHeaders.CustomerId} must be a customer id.");

        return account is null
            ? new(RelatedAccountResolutionKind.None, customerId)
            : Validated(customerId, account);
    }

    private static RelatedAccountResolutionPlan Validated(int? customerId, string account)
    {
        var invalid = RelatedAccountExternalId.Validate(account);

        return invalid is null
            ? new(RelatedAccountResolutionKind.ByExternalId, customerId, account)
            : Reject(400, invalid);
    }

    private static RelatedAccountResolutionPlan Reject(int status, string message)
        => new(RelatedAccountResolutionKind.Reject, ErrorStatus: status, Error: message);
}

/// <summary>
/// Which customer's data a request works on and whether it is an admin (who sees across customers).
/// The queries below are the only place that decides who can see which RAG data, so the rules are
/// the same for chat, voice chat, image generation, image analysis, file tasks and the admin pages.
/// </summary>
public sealed record DataScope(int? CustomerId, Guid? RelatedAccountId, bool IsAdmin)
{
    /// <summary>The customer a new document / instruction is assigned to; every new row must have one.</summary>
    public int RequireCustomerForWrite()
        => CustomerId ?? throw new BadRequestException(
            IsAdmin
                ? $"Choose a customer first (the {RelatedAccountHeaders.CustomerId} header): every document and instruction belongs to a customer."
                : "This API key has no customer, so it cannot create documents or instructions.");

    /// <summary>
    /// Documents the caller may list, open, rebuild and delete. A customer / account sees only its own;
    /// an admin who picked a customer sees all of that customer's documents (every account, or one
    /// account when picked); an admin who picked nothing sees everything, legacy rows included.
    /// </summary>
    public Expression<Func<RagDocument, bool>> ManageableDocuments()
    {
        var customer = CustomerId;
        var account = RelatedAccountId;

        if (IsAdmin && customer is null)
            return d => true;

        if (IsAdmin && account is null)
            return d => d.CustomerId == customer;

        return d => d.CustomerId == customer && d.RelatedAccountId == account;
    }

    /// <summary>
    /// Documents the caller may rebuild or delete <b>by id</b>. An admin reaches any document whatever
    /// customer or account the panel has picked at that moment (the id came from a list the admin was
    /// shown), so changing the picker can never turn an existing document into a "not found". A
    /// customer keeps the <see cref="ManageableDocuments"/> rule.
    /// </summary>
    public Expression<Func<RagDocument, bool>> AddressableDocuments()
    {
        if (IsAdmin)
            return d => true;

        return ManageableDocuments();
    }

    /// <summary>
    /// Documents the AI may retrieve from while answering: the customer's shared documents, the
    /// caller account's own documents, and legacy shared documents (no customer). Never another
    /// customer's, and never another account's.
    /// </summary>
    public Expression<Func<RagDocument, bool>> SearchableDocuments()
    {
        var customer = CustomerId;
        var account = RelatedAccountId;

        return d => d.CustomerId == null
            || (d.CustomerId == customer && (d.RelatedAccountId == null || d.RelatedAccountId == account));
    }

    /// <summary>
    /// The same visibility as <see cref="SearchableDocuments"/>, applied on the vector chunk itself
    /// (chunks carry a copy of their document's owner; optionally also limited to a list of document ids: customer 0 = legacy shared, empty account =
    /// shared by the customer's accounts), so isolation holds whatever other filters a search adds.
    /// </summary>
    public Expression<Func<RagDocumentChunk, bool>> SearchableChunks(List<Guid>? documentIds = null)
    {
        // No customer can never equal a real id (ids start at 1), so only legacy chunks match then.
        var customer = CustomerId ?? -1;
        var account = RelatedAccountId ?? Guid.Empty;
        var noAccount = Guid.Empty;

        // Written out in both shapes (no Expression.Invoke): the vector store translates plain lambdas only.
        if (documentIds is null)
        {
            return c => c.CustomerId == 0
                || (c.CustomerId == customer && (c.RelatedAccountId == noAccount || c.RelatedAccountId == account));
        }

        return c => (c.CustomerId == 0
                || (c.CustomerId == customer && (c.RelatedAccountId == noAccount || c.RelatedAccountId == account)))
            && documentIds.Contains(c.DocumentId);
    }

    /// <summary>Instructions the caller may list and edit (instructions are customer-wide, never per account).</summary>
    public Expression<Func<RagInstruction, bool>> ManageableInstructions()
    {
        var customer = CustomerId;

        if (IsAdmin && customer is null)
            return i => true;

        return i => i.CustomerId == customer;
    }

    /// <summary>
    /// Instructions the caller may open, update or delete <b>by id</b>. A customer reaches only its own.
    /// An admin reaches any instruction whatever customer the panel has picked at that moment: the id
    /// comes from a list the admin was shown (every customer's, one customer's, legacy shared rows
    /// included), so a customer picked or changed since the list was loaded must never turn an
    /// existing instruction into a "404 Not Found". Listing keeps the narrower
    /// <see cref="ManageableInstructions"/> rule.
    /// </summary>
    public Expression<Func<RagInstruction, bool>> AddressableInstructions()
    {
        if (IsAdmin)
            return i => true;

        var customer = CustomerId;

        return i => i.CustomerId == customer;
    }

    /// <summary>Instructions that apply to the caller's chats: the customer's own plus the legacy shared ones (the customer's win per kind).</summary>
    public Expression<Func<RagInstruction, bool>> ApplicableInstructions()
    {
        var customer = CustomerId;

        return i => i.CustomerId == null || i.CustomerId == customer;
    }
}
