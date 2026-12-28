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

        var dto = RagInstructionMapping.ToDto(instruction);

        await RagInstructionMapping.FillNamesAsync(context, new[] { dto }, cancellationToken);

        return dto;
    }
}
