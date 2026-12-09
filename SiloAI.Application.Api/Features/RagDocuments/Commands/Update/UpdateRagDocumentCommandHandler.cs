namespace SiloAI.Application.Api.Features;

public class UpdateRagDocumentCommandHandler(AiApiContext context, ICustomerContext caller) : IRequestHandler<UpdateRagDocumentCommand, RagDocumentDto?>
{
    public async Task<RagDocumentDto?> Handle(UpdateRagDocumentCommand request, CancellationToken cancellationToken)
    {
        // Addressed by id: an admin reaches any document, a customer only the ones of its workspace (see DataScope).
        var document = await context.RagDocuments
            .Where(caller.DataScope.AddressableDocuments())
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (document is null)
        {
            return null;
        }

        var invalid = RagInstructionRules.ValidateMetadata(request.Key, request.Category, request.Tags)
                      ?? RagInstructionRules.OwnerChangeError(caller.DataScope.IsAdmin, document.WorkspaceId, request.WorkspaceId);

        if (invalid is not null)
        {
            throw new SiloValidationException(new List<ValidationResult> { new ValidationResult(invalid) });
        }

        var workspaceChanged = RagInstructionRules.OwnerChanged(document.WorkspaceId, request.WorkspaceId);

        if (workspaceChanged && !await context.Workspaces.AnyAsync(w => w.Id == request.WorkspaceId, cancellationToken))
        {
            throw new SiloValidationException(new List<ValidationResult> { new ValidationResult("فضای کار انتخاب‌شده یافت نشد.") });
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

        if (!workspaceChanged)
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        else
        {
            // The chunks carry a copy of their document's workspace and account (the vector search
            // filters on them), so the document and its chunks move together or not at all.
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            var newWorkspaceId = request.WorkspaceId!.Value;

            document.WorkspaceId = newWorkspaceId;
            document.RelatedAccountId = null;

            await context.SaveChangesAsync(cancellationToken);

            await context.RagDocumentChunks
                .Where(c => c.DocumentId == document.Id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(c => c.WorkspaceId, newWorkspaceId)
                    .SetProperty(c => c.RelatedAccountId, Guid.Empty), cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }

        var names = await WorkspaceNameLookup.LoadAsync(context, new[] { document.WorkspaceId }, cancellationToken);

        return new RagDocumentDto
        {
            Id = document.Id,
            WorkspaceId = document.WorkspaceId,
            WorkspaceName = WorkspaceNameLookup.NameOf(names, document.WorkspaceId),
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
