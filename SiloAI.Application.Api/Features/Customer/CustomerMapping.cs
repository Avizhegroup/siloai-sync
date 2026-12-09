namespace SiloAI.Application.Api.Features;

internal static class CustomerMapping
{
    public static CustomerDto ToDto(Customer customer, decimal balanceToman, string? workspaceName = null) => new()
    {
        Id = customer.Id,
        Name = customer.Name,
        WorkspaceId = customer.WorkspaceId,
        WorkspaceName = workspaceName,
        BalanceToman = balanceToman,
        StopOnInsufficientCredit = customer.StopOnInsufficientCredit,
        Multiplier = customer.Multiplier,
        CreatedAt = customer.CreatedAt
    };
}
