namespace SiloAI.Application.Api.Features;

public class GetAllRagDocumentsQueryHandler(AiApiContext context, ICustomerContext caller) : IRequestHandler<GetAllRagDocumentsQuery, List<RagDocumentDto>>
{
    public async Task<List<RagDocumentDto>> Handle(GetAllRagDocumentsQuery request, CancellationToken cancellationToken)
    {
        var items = await context.RagDocuments
            .AsNoTracking()
            .Where(caller.DataScope.ManageableDocuments())
            .OrderByDescending(d => d.CreateDateTime)
            .Select(d => MapDocument(d))
            .ToListAsync(cancellationToken);

        var names = await WorkspaceNameLookup.LoadAsync(context, items.Select(i => i.WorkspaceId), cancellationToken);

        foreach (var item in items)
        {
            item.WorkspaceName = WorkspaceNameLookup.NameOf(names, item.WorkspaceId);
        }

        return items;
    }

    private static RagDocumentDto MapDocument(RagDocument d) => new()
    {
        Id = d.Id,
        WorkspaceId = d.WorkspaceId,
        FileName = d.FileName,
        OriginalFileName = d.OriginalFileName,
        ContentType = d.ContentType,
        DocType = Enum.TryParse<RagDocType>(d.DocType, out var dt) ? dt : RagDocType.GeneralChat,
        Key = d.Key,
        Category = d.Category,
        Tags = d.Tags,
        FileHash = d.FileHash,
        FileSize = d.FileSize,
        ProcessingStatus = d.ProcessingStatus,
        ProcessingError = d.ProcessingError,
        ChunkCount = d.ChunkCount,
        CreateDateTime = d.CreateDateTime,
        CreatorUserId = d.CreatorUserId,
        LastUpdateDateTime = d.LastUpdateDateTime
    };
}
