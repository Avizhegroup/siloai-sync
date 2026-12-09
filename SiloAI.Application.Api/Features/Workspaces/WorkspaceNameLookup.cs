namespace SiloAI.Application.Api.Features;

/// <summary>Names of the workspaces that own a page of rows, loaded in one query.</summary>
public static class WorkspaceNameLookup
{
    public static async Task<Dictionary<int, string>> LoadAsync(
        AiApiContext context, IEnumerable<int> workspaceIds, CancellationToken cancellationToken)
    {
        var ids = workspaceIds.Distinct().ToList();

        if (ids.Count == 0)
            return new Dictionary<int, string>();

        return await context.Workspaces
            .AsNoTracking()
            .Where(w => ids.Contains(w.Id))
            .ToDictionaryAsync(w => w.Id, w => w.Name, cancellationToken);
    }

    public static string? NameOf(Dictionary<int, string> names, int workspaceId)
        => names.TryGetValue(workspaceId, out var name) ? name : null;
}
