using Microsoft.EntityFrameworkCore;
using SiloAI.Application.Shared;
using SiloAI.Application.Shared.Features;
using SiloAI.Domains;
namespace SiloAI.Application.Api.Features;

/// <summary>
/// What the filter learned about a request: the customer an admin chose, the related account, and the
/// workspace of the customer the request works on (an API key's customer, or the admin's pick).
/// </summary>
public sealed record ResolvedScope(int? SelectedCustomerId, Guid? RelatedAccountId, int? WorkspaceId = null);

public interface IRelatedAccountResolver
{
    Task<ResolvedScope> ResolveAsync(CallerKey? key, string? customerHeader, string? accountHeader, CancellationToken cancellationToken);
}

/// <summary>
/// Executes the decision made by <see cref="RelatedAccountResolutionRules"/>. Related accounts are
/// not managed by anyone: the row for a platform's end user is created the first time its id is seen.
/// </summary>
public sealed class RelatedAccountResolver(AiApiContext context) : IRelatedAccountResolver
{
    public async Task<ResolvedScope> ResolveAsync(
        CallerKey? key, string? customerHeader, string? accountHeader, CancellationToken cancellationToken)
    {
        var plan = RelatedAccountResolutionRules.Decide(key, customerHeader, accountHeader);

        if (plan.Kind == RelatedAccountResolutionKind.Reject)
            throw new BadRequestException(plan.Error ?? "Bad request.");

        // Only an admin picks a customer; an API key's customer comes from the key itself.
        int? selectedCustomerId = null;
        if (key is null && plan.CustomerId is { } chosen)
        {
            if (!await context.Customers.AsNoTracking().AnyAsync(c => c.Id == chosen, cancellationToken))
                throw new NotFoundException("Customer not found.");

            selectedCustomerId = chosen;
        }

        // The workspace of the customer the request works on: it decides which knowledge is visible.
        var dataCustomerId = key?.CustomerId ?? selectedCustomerId;
        int? workspaceId = null;

        if (dataCustomerId is { } dataCustomer)
        {
            workspaceId = await context.Customers.AsNoTracking()
                .Where(c => c.Id == dataCustomer)
                .Select(c => (int?)c.WorkspaceId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (plan.Kind == RelatedAccountResolutionKind.None)
            return new ResolvedScope(selectedCustomerId, null, workspaceId);

        var accountId = await GetOrCreateAsync(plan.CustomerId!.Value, plan.ExternalId!, cancellationToken);

        return new ResolvedScope(selectedCustomerId, accountId, workspaceId);
    }

    private async Task<Guid> GetOrCreateAsync(int customerId, string externalId, CancellationToken cancellationToken)
    {
        var existing = await context.CustomerRelatedAccounts.AsNoTracking()
            .Where(a => a.CustomerId == customerId && a.ExternalId == externalId)
            .Select(a => (Guid?)a.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (existing.HasValue)
            return existing.Value;

        var account = new CustomerRelatedAccount
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            ExternalId = externalId,
            CreateDateTime = DateTime.Now
        };

        context.CustomerRelatedAccounts.Add(account);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return account.Id;
        }
        catch (DbUpdateException)
        {
            // Two first calls raced: the unique (customer, external id) index let only one in.
            context.Entry(account).State = EntityState.Detached;

            return await context.CustomerRelatedAccounts.AsNoTracking()
                .Where(a => a.CustomerId == customerId && a.ExternalId == externalId)
                .Select(a => a.Id)
                .FirstAsync(cancellationToken);
        }
    }
}
