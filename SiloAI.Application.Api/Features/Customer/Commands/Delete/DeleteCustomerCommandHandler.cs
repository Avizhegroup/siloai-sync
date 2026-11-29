namespace SiloAI.Application.Api.Features;

public class DeleteCustomerCommandHandler(AiApiContext context) : IRequestHandler<DeleteCustomerCommand, bool>
{
    public async Task<bool> Handle(DeleteCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = await context.Customers.FindAsync([request.Id], cancellationToken);

        if (customer is null)
            return false;

        // A customer's workspaces hold its tenants' data: delete them (workspace by workspace) first.
        var hasLiveWorkspaces = await context.Workspaces
            .AnyAsync(w => w.CustomerId == request.Id && w.Status != WorkspaceStatus.Deleted, cancellationToken);

        if (hasLiveWorkspaces)
            throw new BadRequestException("This customer still has workspaces. Delete them first.");

        // Only tombstones of deleted workspaces are left; they (and the keys that pointed at them) go with the customer.
        await context.AiApiKeys
            .Where(k => k.CustomerId == request.Id)
            .ExecuteDeleteAsync(cancellationToken);

        await context.Workspaces
            .Where(w => w.CustomerId == request.Id)
            .ExecuteDeleteAsync(cancellationToken);

        context.Customers.Remove(customer);
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }
}
