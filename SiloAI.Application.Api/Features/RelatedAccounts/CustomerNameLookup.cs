namespace SiloAI.Application.Api.Features;

/// <summary>
/// Names of the customers that own a page of rows, loaded in one query, so the admin lists can show
/// "who does this belong to" without a join per row. A row without a customer (legacy shared data)
/// has no name.
/// </summary>
public static class CustomerNameLookup
{
    public static async Task<Dictionary<int, string>> LoadAsync(
        AiApiContext context, IEnumerable<int?> customerIds, CancellationToken cancellationToken)
    {
        var ids = customerIds.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();

        if (ids.Count == 0)
            return new Dictionary<int, string>();

        return await context.Customers
            .AsNoTracking()
            .Where(c => ids.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
    }

    public static string? NameOf(Dictionary<int, string> names, int? customerId)
        => customerId is { } id && names.TryGetValue(id, out var name) ? name : null;
}
