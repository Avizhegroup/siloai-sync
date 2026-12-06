using SiloAI.Agent.Chat;
using System.Net;

namespace SiloAI.Application.Api.Features;

public class UpdateRagInstructionCommandHandler(AiApiContext context, ChatAgentCache agentCache, ICustomerContext caller) : IRequestHandler<UpdateRagInstructionCommand, RagInstructionDto?>
{
    public async Task<RagInstructionDto?> Handle(UpdateRagInstructionCommand request, CancellationToken cancellationToken)
    {
        // Addressed by id: an admin reaches any instruction, a customer only its own (see DataScope).
        var instruction = await context.RagInstructions
            .Where(caller.DataScope.AddressableInstructions())
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken);

        if (instruction is null)
        {
            return null;
        }

        var invalid = RagInstructionRules.Validate(request.Content, request.Key, request.Category, request.Tags);

        if (invalid is not null)
        {
            throw new SiloValidationException(new List<ValidationResult> { new ValidationResult(invalid) });
        }

        var ownerError = RagInstructionRules.OwnerChangeError(caller.DataScope.IsAdmin, instruction.CustomerId, request.CustomerId);

        if (ownerError is not null)
        {
            throw new SiloValidationException(new List<ValidationResult> { new ValidationResult(ownerError) });
        }

        var ownerChanged = RagInstructionRules.OwnerChanged(instruction.CustomerId, request.CustomerId);

        if (ownerChanged && !await context.Customers.AnyAsync(c => c.Id == request.CustomerId, cancellationToken))
        {
            throw new SiloValidationException(new List<ValidationResult> { new ValidationResult("مشتری انتخاب‌شده یافت نشد.") });
        }

        var targetCustomerId = ownerChanged ? request.CustomerId : instruction.CustomerId;

        // One systematic instruction per customer and document type: checked when this one becomes
        // systematic or moves to another customer, so an instruction that already is can still be edited.
        if (RagInstructionRules.MustCheckSystematicUniqueness(instruction.IsSystematic, request.IsSystematic, ownerChanged))
        {
            var duplicate = await context.RagInstructions
                .AnyAsync(x => x.Id != instruction.Id
                               && x.DocType == instruction.DocType
                               && x.IsSystematic
                               && x.CustomerId == targetCustomerId, cancellationToken);

            if (duplicate)
            {
                var docTypeDisplay = ((RagDocType)instruction.DocType).ToDisplay();

                throw new SiloValidationException(new List<ValidationResult>
                {
                    new ValidationResult($"برای نوع سند '{docTypeDisplay}' یک دستورالعمل سیستماتیک دیگر قبلاً ثبت شده است.")
                });
            }
        }

        var rawContent = WebUtility.HtmlDecode(request.Content);

        instruction.CustomerId = targetCustomerId;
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
