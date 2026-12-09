using System.Net;
using SiloAI.Agent.Chat;

namespace SiloAI.Application.Api.Features;

public class CreateRagInstructionCommandHandler(AiApiContext context, ChatAgentCache agentCache, ICustomerContext caller) : IRequestHandler<CreateRagInstructionCommand, RagInstructionDto>
{
    public async Task<RagInstructionDto> Handle(CreateRagInstructionCommand request, CancellationToken cancellationToken)
    {
        var scope = caller.DataScope;

        var invalid = RagInstructionRules.Validate(request.Content, request.Key, request.Category, request.Tags);

        if (invalid is not null)
        {
            throw Invalid(invalid);
        }

        // Every instruction belongs to a workspace, and optionally to one customer of it.
        // A customer's key writes to its own workspace and its own customer; an admin chooses.
        var workspaceId = scope.RequireWorkspaceForWrite(request.WorkspaceId);

        int? customerId;

        if (scope.IsAdmin)
        {
            if (!await context.Workspaces.AnyAsync(w => w.Id == workspaceId, cancellationToken))
            {
                throw Invalid("فضای کار انتخاب‌شده یافت نشد.");
            }

            int? customerWorkspaceId = null;

            if (request.CustomerId is { } requestedCustomerId)
            {
                customerWorkspaceId = await context.Customers
                    .AsNoTracking()
                    .Where(c => c.Id == requestedCustomerId)
                    .Select(c => (int?)c.WorkspaceId)
                    .FirstOrDefaultAsync(cancellationToken);
            }

            var plan = WorkspaceRules.PlanNewInstructionOwner(workspaceId, request.CustomerId, customerWorkspaceId);

            if (plan.Error is not null)
            {
                throw Invalid(plan.Error);
            }

            customerId = plan.CustomerId;
        }
        else
        {
            customerId = scope.RequireCustomerForWrite();
        }

        if (request.IsSystematic)
        {
            var existingSystematic = await context.RagInstructions
                .AnyAsync(x => x.DocType == (int)request.DocType
                               && x.IsSystematic
                               && x.WorkspaceId == workspaceId
                               && x.CustomerId == customerId, cancellationToken);

            if (existingSystematic)
            {
                var docTypeDisplay = request.DocType.Value.ToDisplay();
                throw Invalid($"برای نوع سند '{docTypeDisplay}' یک دستورالعمل سیستماتیک دیگر قبلاً برای همین مشتری/فضای کار ثبت شده است.");
            }
        }

        var now = DateTime.Now;

        var rawContent = WebUtility.HtmlDecode(request.Content);

        RagInstruction instruction = new()
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            CustomerId = customerId,
            DocType = (int)request.DocType,
            Key = RagInstructionRules.NormalizeOptional(request.Key),
            Category = RagInstructionRules.NormalizeOptional(request.Category),
            Tags = RagInstructionRules.NormalizeOptional(request.Tags),
            Content = rawContent,
            IsSystematic = request.IsSystematic,
            IsActive = true,
            CreateDateTime = now,
            CreatorUserId = request.CreatorUserId,
            LastUpdateDateTime = now,
            LastUpdateUserId = request.CreatorUserId
        };

        context.RagInstructions.Add(instruction);

        await context.SaveChangesAsync(cancellationToken);

        agentCache.InvalidateInstructions(instruction.DocType);

        var dto = RagInstructionMapping.ToDto(instruction);

        await RagInstructionMapping.FillNamesAsync(context, new[] { dto }, cancellationToken);

        return dto;
    }

    private static SiloValidationException Invalid(string message)
        => new(new List<ValidationResult> { new ValidationResult(message) });
}
