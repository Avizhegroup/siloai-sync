namespace SiloAI.Application.Api.Features;

internal static class RagInstructionMapping
{
    public static RagInstructionDto ToDto(RagInstruction x) => new()
    {
        Id = x.Id,
        WorkspaceId = x.WorkspaceId,
        CustomerId = x.CustomerId,
        DocType = (RagDocType)x.DocType,
        Key = x.Key,
        Category = x.Category,
        Tags = x.Tags,
        Content = x.Content,
        IsSystematic = x.IsSystematic,
        IsActive = x.IsActive,
        CreateDateTime = x.CreateDateTime,
        LastUpdateDateTime = x.LastUpdateDateTime
    };

    /// <summary>Fills the workspace and customer names of a page of instructions (two small queries).</summary>
    public static async Task FillNamesAsync(
        AiApiContext context, IReadOnlyCollection<RagInstructionDto> items, CancellationToken cancellationToken)
    {
        var customerNames = await CustomerNameLookup.LoadAsync(context, items.Select(i => i.CustomerId), cancellationToken);
        var workspaceNames = await WorkspaceNameLookup.LoadAsync(context, items.Select(i => i.WorkspaceId), cancellationToken);

        foreach (var item in items)
        {
            item.CustomerName = CustomerNameLookup.NameOf(customerNames, item.CustomerId);
            item.WorkspaceName = WorkspaceNameLookup.NameOf(workspaceNames, item.WorkspaceId);
        }
    }
}
