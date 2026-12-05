namespace SiloAI.Application.Api.Features;

public class GetAllRagInstructionsQueryHandler(AiApiContext context, ICustomerContext caller) : IRequestHandler<GetAllRagInstructionsQuery, List<RagInstructionDto>>
{
    public async Task<List<RagInstructionDto>> Handle(GetAllRagInstructionsQuery request, CancellationToken cancellationToken)
    {
        var query = context.RagInstructions.AsNoTracking().Where(caller.DataScope.ManageableInstructions());

        if (request.DocType.HasValue)
        {
            query = query.Where(x => x.DocType == (int)request.DocType);
        }

        if (request.IsActive.HasValue)
        { 
            query = query.Where(x => x.IsActive == request.IsActive.Value);
        }

        var items = await query.OrderBy(x => x.CreateDateTime)
                               .Select(x => MapInstruction(x))
                               .ToListAsync(cancellationToken);

        var names = await CustomerNameLookup.LoadAsync(context, items.Select(i => i.CustomerId), cancellationToken);

        foreach (var item in items)
        {
            item.CustomerName = CustomerNameLookup.NameOf(names, item.CustomerId);
        }

        return items;
    }

    private static RagInstructionDto MapInstruction(RagInstruction x) => new()
    {
        Id = x.Id,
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
}
