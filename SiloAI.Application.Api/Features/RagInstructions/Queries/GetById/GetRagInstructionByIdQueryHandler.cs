namespace SiloAI.Application.Api.Features;

public class GetRagInstructionByIdQueryHandler(AiApiContext context, ICustomerContext caller) : IRequestHandler<GetRagInstructionByIdQuery, RagInstructionDto?>
{
    public async Task<RagInstructionDto?> Handle(GetRagInstructionByIdQuery request, CancellationToken cancellationToken)
    {
        var instruction = await context.RagInstructions
            .AsNoTracking()
            .Where(caller.DataScope.AddressableInstructions())
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken);

        if (instruction is null) return null;

        var names = await CustomerNameLookup.LoadAsync(context, new[] { instruction.CustomerId }, cancellationToken);

        return new RagInstructionDto
        {
            Id = instruction.Id,
            CustomerId = instruction.CustomerId,
            CustomerName = CustomerNameLookup.NameOf(names, instruction.CustomerId),
            DocType = (RagDocType)instruction.DocType,
            Key = instruction.Key,
            Category = instruction.Category,
            Tags = instruction.Tags,
            Content = instruction.Content,
            IsSystematic = instruction.IsSystematic,
            IsActive = instruction.IsActive,
            CreateDateTime = instruction.CreateDateTime,
            LastUpdateDateTime = instruction.LastUpdateDateTime
        };
    }
}
