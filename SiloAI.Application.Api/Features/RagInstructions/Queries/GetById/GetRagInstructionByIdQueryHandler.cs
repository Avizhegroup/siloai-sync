namespace SiloAI.Application.Api.Features;

public class GetRagInstructionByIdQueryHandler(AiApiContext context, ICustomerContext caller) : IRequestHandler<GetRagInstructionByIdQuery, RagInstructionDto?>
{
    public async Task<RagInstructionDto?> Handle(GetRagInstructionByIdQuery request, CancellationToken cancellationToken)
    {
        var scope = WorkspaceDefaults.InstructionScope(caller.WorkspaceId);

        var instruction = await context.RagInstructions
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.WorkspaceId == scope, cancellationToken);

        if (instruction is null) return null;

        return new RagInstructionDto
        {
            Id = instruction.Id,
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
