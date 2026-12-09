namespace SiloAI.Application.Api.Features;

public class GetAllCustomersQueryHandler(AiApiContext context) : IRequestHandler<GetAllCustomersQuery, List<CustomerDto>>
{
    public async Task<List<CustomerDto>> Handle(GetAllCustomersQuery request, CancellationToken cancellationToken)
    {
        return await context.Customers
            .AsNoTracking()
            .OrderByDescending(c => c.CreatedAt)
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
            .ToListAsync(cancellationToken);
    }
}
