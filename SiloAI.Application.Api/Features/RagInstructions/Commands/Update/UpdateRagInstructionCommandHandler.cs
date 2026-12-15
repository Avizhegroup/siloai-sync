using SiloAI.Agent.Chat;
using System.Net;

namespace SiloAI.Application.Api.Features;

public class UpdateRagInstructionCommandHandler(AiApiContext context, ChatAgentCache agentCache, ICustomerContext caller) : IRequestHandler<UpdateRagInstructionCommand, RagInstructionDto?>
{
    public async Task<RagInstructionDto?> Handle(UpdateRagInstructionCommand request, CancellationToken cancellationToken)
    {
        var isAdmin = caller.DataScope.IsAdmin;

        // Addressed by id: an admin reaches any instruction, a customer only its own (see DataScope).
        var instruction = await context.RagInstructions
            .Where(caller.DataScope.AddressableInstructions())
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken);

        if (instruction is null)
        {
            return null;
        }

        var invalid = RagInstructionRules.Validate(request.Content, request.Key, request.Category, request.Tags)
                      ?? RagInstructionRules.OwnerChangeError(isAdmin, instruction.WorkspaceId, request.WorkspaceId)
                      ?? RagInstructionRules.OwnerChangeError(isAdmin, instruction.CustomerId, request.CustomerId)
                      ?? (!isAdmin && request.WorkspaceWide ? "فقط مدیر می‌تواند دامنه‌ی دستورالعمل را تغییر دهد." : null);

        if (invalid is not null)
        {
            throw Invalid(invalid);
        }

        if (request.WorkspaceId.HasValue
            && request.WorkspaceId != instruction.WorkspaceId
            && !await context.Workspaces.AnyAsync(w => w.Id == request.WorkspaceId, cancellationToken))
        {
            throw Invalid("فضای کار انتخاب‌شده یافت نشد.");
        }

        int? requestedCustomerWorkspaceId = null;

        if (request.CustomerId is { } requestedCustomerId)
        {
            requestedCustomerWorkspaceId = await context.Customers
                .AsNoTracking()
                .Where(c => c.Id == requestedCustomerId)
                .Select(c => (int?)c.WorkspaceId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var plan = WorkspaceRules.PlanInstructionOwner(
            instruction.WorkspaceId, instruction.CustomerId,
            request.WorkspaceId, request.CustomerId, request.WorkspaceWide,
            requestedCustomerWorkspaceId);

        if (plan.Error is not null)
        {
            throw Invalid(plan.Error);
        }

        var ownerChanged = plan.WorkspaceId != instruction.WorkspaceId || plan.CustomerId != instruction.CustomerId;

        // One systematic instruction per owner (a customer, or a whole workspace) and document type:
        // checked when this one becomes systematic or moves, so an instruction that already is can
        // still be edited.
        if (RagInstructionRules.MustCheckSystematicUniqueness(instruction.IsSystematic, request.IsSystematic, ownerChanged))
        {
            var duplicate = await context.RagInstructions
                .AnyAsync(x => x.Id != instruction.Id
                               && x.DocType == instruction.DocType
                               && x.IsSystematic
                               && x.WorkspaceId == plan.WorkspaceId
                               && x.CustomerId == plan.CustomerId, cancellationToken);

            if (duplicate)
            {
                var docTypeDisplay = ((RagDocType)instruction.DocType).ToDisplay();

                throw Invalid($"برای نوع سند '{docTypeDisplay}' یک دستورالعمل سیستماتیک دیگر قبلاً برای همین مشتری/فضای کار ثبت شده است.");
            }
        }

        var rawContent = WebUtility.HtmlDecode(request.Content);

        instruction.WorkspaceId = plan.WorkspaceId;
        instruction.CustomerId = plan.CustomerId;
        instruction.Key = RagInstructionRules.NormalizeOptional(request.Key);
        instruction.Category = RagInstructionRules.NormalizeOptional(request.Category);
        instruction.Tags = RagInstructionRules.NormalizeOptional(request.Tags);
        instruction.Content = rawContent;
        instruction.IsSystematic = request.IsSystematic;
        instruction.IsActive = request.IsActive;
        instruction.LastUpdateDateTime = DateTime.Now;
        instruction.LastUpdateUserId = request.UpdaterUserId;

        await context.SaveChangesAsync(cancellationToken);

        agentCache.InvalidateInstructions(instruction.DocType);

        var dto = RagInstructionMapping.ToDto(instruction);

        await RagInstructionMapping.FillNamesAsync(context, new[] { dto }, cancellationToken);

        return dto;
    }

    private static SiloValidationException Invalid(string message)
        => new(new List<ValidationResult> { new ValidationResult(message) });
}
