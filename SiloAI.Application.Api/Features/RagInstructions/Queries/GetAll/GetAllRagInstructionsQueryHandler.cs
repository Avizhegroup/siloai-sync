namespace SiloAI.Application.Api.Features;

public class GetAllRagInstructionsQueryHandler(AiApiContext context, ICustomerContext caller) : IRequestHandler<GetAllRagInstructionsQuery, List<RagInstructionDto>>
{
    public async Task<List<RagInstructionDto>> Handle(GetAllRagInstructionsQuery request, CancellationToken cancellationToken)
    {
        var scope = WorkspaceDefaults.InstructionScope(caller.WorkspaceId);

        var query = context.RagInstructions.AsNoTracking().Where(x => x.WorkspaceId == scope);

        if (request.DocType.HasValue)
        {
            query = query.Where(x => x.DocType == (int)request.DocType);
        }

        if (request.IsActive.HasValue)
        { 
            query = query.Where(x => x.IsActive == request.IsActive.Value);
        }

        return await query.OrderBy(x => x.CreateDateTime)
                          .Select(x => MapInstruction(x))
                          .ToListAsync(cancellationToken);
    }

    private static RagInstructionDto MapInstruction(RagInstruction x) => new()
    {
        Id = x.Id,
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
}
