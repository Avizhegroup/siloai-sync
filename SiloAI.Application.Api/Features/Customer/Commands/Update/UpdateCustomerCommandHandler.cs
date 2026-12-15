using SiloAI.Agent.Chat;

namespace SiloAI.Application.Api.Features;

/// <summary>
/// Edits a customer's name, workspace, credit policy and pricing profile. It never touches the credit:
/// the balance lives only in the ledger and changes through top-ups, adjustments and usage.
/// </summary>
public class UpdateCustomerCommandHandler(AiApiContext context, ChatAgentCache agentCache) : IRequestHandler<UpdateCustomerCommand, CustomerDto?>
{
    public async Task<CustomerDto?> Handle(UpdateCustomerCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new BadRequestException("نام مشتری الزامی است.");

        var problem = PricingFormula.ValidateMultiplier(request.Multiplier);
        if (problem is not null)
            throw new BadRequestException(problem);

        var customer = await context.Customers.FindAsync([request.Id], cancellationToken);

        if (customer is null)
            return null;

        var workspaceChanged = request.WorkspaceId.HasValue && request.WorkspaceId != customer.WorkspaceId;

        if (workspaceChanged)
        {
            if (!await context.Workspaces.AnyAsync(w => w.Id == request.WorkspaceId, cancellationToken))
                throw new BadRequestException("فضای کار انتخاب‌شده یافت نشد.");

            // An instruction limited to this customer belongs to the customer's workspace, so it moves
            // along with the customer; the documents private to the customer's related accounts too.
            var newWorkspaceId = request.WorkspaceId!.Value;

            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            customer.WorkspaceId = newWorkspaceId;

            await context.SaveChangesAsync(cancellationToken);

            await context.RagInstructions
                .Where(i => i.CustomerId == customer.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.WorkspaceId, newWorkspaceId), cancellationToken);

            var accountIds = await context.CustomerRelatedAccounts
                .Where(a => a.CustomerId == customer.Id)
                .Select(a => a.Id)
                .ToListAsync(cancellationToken);

            if (accountIds.Count > 0)
            {
                var documentIds = await context.RagDocuments
                    .Where(d => d.RelatedAccountId != null && accountIds.Contains(d.RelatedAccountId.Value))
                    .Select(d => d.Id)
                    .ToListAsync(cancellationToken);

                await context.RagDocuments
                    .Where(d => documentIds.Contains(d.Id))
                    .ExecuteUpdateAsync(s => s.SetProperty(d => d.WorkspaceId, newWorkspaceId), cancellationToken);

                await context.RagDocumentChunks
                    .Where(c => documentIds.Contains(c.DocumentId))
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.WorkspaceId, newWorkspaceId), cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            // The instructions a chat uses depend on the customer's workspace: drop every cached set.
            foreach (var docType in Enum.GetValues<RagDocType>())
                agentCache.InvalidateInstructions((int)docType);
        }

        customer.Name = request.Name.Trim();
        customer.StopOnInsufficientCredit = request.StopOnInsufficientCredit;
        customer.Multiplier = request.Multiplier;

        await context.SaveChangesAsync(cancellationToken);

        var balance = await context.LedgerAccounts
            .AsNoTracking()
            .Where(a => a.CustomerId == customer.Id)
            .Select(a => a.BalanceToman)
            .SingleOrDefaultAsync(cancellationToken);

        var workspaceName = await context.Workspaces
            .AsNoTracking()
            .Where(w => w.Id == customer.WorkspaceId)
            .Select(w => w.Name)
            .FirstOrDefaultAsync(cancellationToken);

        return CustomerMapping.ToDto(customer, balance, workspaceName);
    }
}
