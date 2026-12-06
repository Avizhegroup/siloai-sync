namespace SiloAI.Application.Api.Features;

public class UpdateRagDocumentCommandHandler(AiApiContext context, ICustomerContext caller) : IRequestHandler<UpdateRagDocumentCommand, RagDocumentDto?>
{
    public async Task<RagDocumentDto?> Handle(UpdateRagDocumentCommand request, CancellationToken cancellationToken)
    {
        // Addressed by id: an admin reaches any document, a customer only its own (see DataScope).
        var document = await context.RagDocuments
            .Where(caller.DataScope.AddressableDocuments())
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (document is null)
        {
            return null;
        }

        var invalid = RagInstructionRules.ValidateMetadata(request.Key, request.Category, request.Tags)
                      ?? RagInstructionRules.OwnerChangeError(caller.DataScope.IsAdmin, document.CustomerId, request.CustomerId);

        if (invalid is not null)
        {
            throw new SiloValidationException(new List<ValidationResult> { new ValidationResult(invalid) });
        }

        var ownerChanged = RagInstructionRules.OwnerChanged(document.CustomerId, request.CustomerId);

        if (ownerChanged && !await context.Customers.AnyAsync(c => c.Id == request.CustomerId, cancellationToken))
        {
            throw new SiloValidationException(new List<ValidationResult> { new ValidationResult("مشتری انتخاب‌شده یافت نشد.") });
        }

        if (request.DocType.HasValue)
        {
            document.DocType = request.DocType.Value.ToString();
        }

        document.Key = RagInstructionRules.NormalizeOptional(request.Key);
        document.Category = RagInstructionRules.NormalizeOptional(request.Category);
        document.Tags = RagInstructionRules.NormalizeOptional(request.Tags);
        document.LastUpdateDateTime = DateTime.Now;
        document.LastUpdateUserId = request.UpdaterUserId;

        if (!ownerChanged)
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        else
        {
            // The chunks carry a copy of their document's owner (the vector search filters on it), so the
            // document and its chunks move together or not at all.
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            var newCustomerId = request.CustomerId!.Value;

            document.CustomerId = newCustomerId;
            document.RelatedAccountId = null;

            await context.SaveChangesAsync(cancellationToken);

            await context.RagDocumentChunks
                .Where(c => c.DocumentId == document.Id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(c => c.CustomerId, newCustomerId)
                    .SetProperty(c => c.RelatedAccountId, Guid.Empty), cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }

        var names = await CustomerNameLookup.LoadAsync(context, new[] { document.CustomerId }, cancellationToken);

        return new RagDocumentDto
        {
            Id = document.Id,
            CustomerId = document.CustomerId,
            CustomerName = CustomerNameLookup.NameOf(names, document.CustomerId),
            FileName = document.FileName,
            OriginalFileName = document.OriginalFileName,
            ContentType = document.ContentType,
            DocType = Enum.TryParse<RagDocType>(document.DocType, out var dt) ? dt : RagDocType.GeneralChat,
            Key = document.Key,
            Category = document.Category,
            Tags = document.Tags,
            FileHash = document.FileHash,
            FileSize = document.FileSize,
            ProcessingStatus = document.ProcessingStatus,
            ProcessingError = document.ProcessingError,
            ChunkCount = document.ChunkCount,
            CreateDateTime = document.CreateDateTime,
            CreatorUserId = document.CreatorUserId,
            LastUpdateDateTime = document.LastUpdateDateTime
        };
    }
}
