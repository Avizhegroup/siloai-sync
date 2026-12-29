namespace SiloAI.Application.Api.Features;

public class SetModelAssignmentCommandHandler(AiApiContext context) : IRequestHandler<SetModelAssignmentCommand, ModelAssignmentDto>
{
    public async Task<ModelAssignmentDto> Handle(SetModelAssignmentCommand request, CancellationToken cancellationToken)
    {
        var input = request.Request;

        var model = await context.AiModels
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == input.AiModelId, cancellationToken)
            ?? throw new InvalidOperationException($"AiModel '{input.AiModelId}' was not found.");


        if (!model.IsActive)
            throw new InvalidOperationException("Cannot assign an inactive model.");

        var mismatch = DecisionRules.ValidateAssignment(model.Kind, input.Feature);

        if (mismatch is not null)
            throw new InvalidOperationException(mismatch);

        var existing = await context.CustomerModelAssignments
            .FirstOrDefaultAsync(a => a.CustomerId == input.CustomerId && a.Feature == input.Feature, cancellationToken);

        var now = DateTime.Now;

        if (existing is null)
        {
            existing = new CustomerModelAssignment
            {
                Id = Guid.NewGuid(),
                CustomerId = input.CustomerId,
                Feature = input.Feature,
                CreatedAt = now
            };
            context.CustomerModelAssignments.Add(existing);
        }

        existing.AiModelId = input.AiModelId;
        existing.UpdatedAt = now;

        await context.SaveChangesAsync(cancellationToken);

        return new ModelAssignmentDto
        {
            Feature = input.Feature,
            AiModelId = model.Id,
            AiModelName = model.Name,
            IsOverride = input.CustomerId is not null
        };
    }
}
