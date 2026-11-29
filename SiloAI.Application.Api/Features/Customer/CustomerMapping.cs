namespace SiloAI.Application.Api.Features;

internal static class CustomerMapping
{
    public static CustomerDto ToDto(Customer customer, decimal balanceToman) => new()
    {
        Id = customer.Id,
        Name = customer.Name,
        BalanceToman = balanceToman,
        StopOnInsufficientCredit = customer.StopOnInsufficientCredit,
                DefaultMaxDocumentsPerWorkspace = customer.DefaultMaxDocumentsPerWorkspace,
                DefaultMaxStorageMbPerWorkspace = customer.DefaultMaxStorageMbPerWorkspace,
                DefaultMaxRequestsPerWorkspacePerDay = customer.DefaultMaxRequestsPerWorkspacePerDay,
        Multiplier = customer.Multiplier,
        CreatedAt = customer.CreatedAt
    };
}
