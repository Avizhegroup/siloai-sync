namespace SiloAI.Application.Api.Features;

public class GetCustomerByIdQueryHandler(AiApiContext context) : IRequestHandler<GetCustomerByIdQuery, CustomerDto?>
{
    public async Task<CustomerDto?> Handle(GetCustomerByIdQuery request, CancellationToken cancellationToken)
    {
        return await context.Customers
            .AsNoTracking()
            .Where(c => c.Id == request.Id)
            .Select(c => new CustomerDto
            {
                Id = c.Id,
                Name = c.Name,
                WorkspaceId = c.WorkspaceId,
                WorkspaceName = c.Workspace != null ? c.Workspace.Name : null,
                BalanceToman = c.LedgerAccount != null ? c.LedgerAccount.BalanceToman : 0m,
                StopOnInsufficientCredit = c.StopOnInsufficientCredit,
                Multiplier = c.Multiplier,
                CreatedAt = c.CreatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);
    }
}
