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
                               .Select(x => RagInstructionMapping.ToDto(x))
                               .ToListAsync(cancellationToken);

        await RagInstructionMapping.FillNamesAsync(context, items, cancellationToken);

        return items;
    }
}
