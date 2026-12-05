using System.Net;
using SiloAI.Agent.Chat;

namespace SiloAI.Application.Api.Features;

public class CreateRagInstructionCommandHandler(AiApiContext context, ChatAgentCache agentCache, ICustomerContext caller) : IRequestHandler<CreateRagInstructionCommand, RagInstructionDto>
{
    public async Task<RagInstructionDto> Handle(CreateRagInstructionCommand request, CancellationToken cancellationToken)
    {
        // Instructions are customer-wide: every instruction belongs to a customer.
        var customerId = caller.DataScope.RequireCustomerForWrite();

        var invalid = RagInstructionRules.Validate(request.Content, request.Key, request.Category, request.Tags);

        if (invalid is not null)
        {
            throw new SiloValidationException(new List<ValidationResult> { new ValidationResult(invalid) });
        }

        if (request.IsSystematic)
        {
            var existingSystematic = await context.RagInstructions
                .AnyAsync(x => x.DocType == (int)request.DocType && x.IsSystematic && x.CustomerId == customerId, cancellationToken);

            if (existingSystematic)
            {
                var docTypeDisplay = request.DocType.Value.ToDisplay();
                throw new SiloValidationException(new List<ValidationResult>
                {
                    new ValidationResult($"برای نوع سند '{docTypeDisplay}' یک دستورالعمل سیستماتیک دیگر قبلاً ثبت شده است.")
                });
            }
        }

        var now = DateTime.Now;

        var rawContent = WebUtility.HtmlDecode(request.Content);

        RagInstruction instruction = new()
        {
            Id = Guid.NewGuid(),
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

        var names = await CustomerNameLookup.LoadAsync(context, new[] { instruction.CustomerId }, cancellationToken);

        return new()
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
