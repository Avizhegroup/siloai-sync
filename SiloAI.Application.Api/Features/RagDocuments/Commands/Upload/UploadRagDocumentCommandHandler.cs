using System.Security.Cryptography;
using SiloAI.Application.Api.Services;

namespace SiloAI.Application.Api.Features;

public class UploadRagDocumentCommandHandler(
    AiApiContext context,
    IRagIndexingService indexing,
    ICustomerContext caller,
    ICreditLedgerService ledgerService,
    IPricingEngine pricingEngine,
    IAiModelResolver modelResolver) : IRequestHandler<UploadRagDocumentCommand, RagUploadResponseDto>
{
    public async Task<RagUploadResponseDto> Handle(UploadRagDocumentCommand request, CancellationToken cancellationToken)
    {
        // Every document belongs to a workspace (and optionally to one related account of its customers):
        // a customer's key writes to its own workspace; an admin chooses one.
        var scope = caller.DataScope;
        var workspaceId = scope.RequireWorkspaceForWrite(request.WorkspaceId);

        if (!await context.Workspaces.AnyAsync(w => w.Id == workspaceId, cancellationToken))
            throw new BadRequestException("The chosen workspace does not exist.");

        // Refuse before any provider call when there is no credit.
        await ledgerService.EnsureCreditAsync(caller.CustomerId, cancellationToken);

        var now = DateTime.Now;
        var extension = (Path.GetExtension(request.FileName) ?? string.Empty).ToLowerInvariant();

        string hash;
        using (var ms = new MemoryStream(request.FileContent))
        {
            hash = ComputeSha256(ms);
        }

        var document = new RagDocument
        {
            Id = Guid.NewGuid(),
            FileName = $"{Guid.NewGuid():N}{extension}",
            OriginalFileName = request.FileName,
            ContentType = string.IsNullOrWhiteSpace(request.ContentType) ? "application/octet-stream" : request.ContentType,
            WorkspaceId = workspaceId,
            RelatedAccountId = scope.RelatedAccountId,
            DocType = (request.DocType ?? RagDocType.GeneralChat).ToString(),
            Key = string.IsNullOrWhiteSpace(request.Key) ? null : request.Key.Trim(),
            Category = request.Category,
            Tags = request.Tags,
            FileHash = hash,
            FileSize = request.FileContent.Length,
            ProcessingStatus = RagProcessingStatus.Pending,
            ChunkCount = 0,
            CreateDateTime = now,
            CreatorUserId = request.CreatorUserId,
            LastUpdateDateTime = now,
            LastUpdateUserId = request.CreatorUserId
        };

        context.RagDocuments.Add(document);
        await context.SaveChangesAsync(cancellationToken);

        using var indexStream = new MemoryStream(request.FileContent);
        var result = await indexing.IndexAsync(
            document.Id, indexStream, request.FileName, document.ContentType, cancellationToken);

        var price = await ChargeEmbeddingAsync(document, result, cancellationToken);

        return new RagUploadResponseDto
        {
            DocumentId = result.DocumentId,
            ChunkCount = result.ChunkCount,
            ProcessingStatus = result.Status,
            ProcessingError = result.Error,
            Price = price
        };
    }

    /// <summary>
    /// Embedding is real provider cost, so it is billed like every other feature: tokens of the
    /// embedded chunks × the embedding model's price × the global rate × the customer's multiplier.
    /// Admin (unmetered) uploads are not billed.
    /// </summary>
    private async Task<RequestPriceDto?> ChargeEmbeddingAsync(
        RagDocument document, RagIndexingResult result, CancellationToken cancellationToken)
    {
        if (caller.CustomerId is not { } customerId)
            return null;

        if (result.TokenCount <= 0 || result.Status != RagProcessingStatus.Completed)
            return RequestPriceDto.Free;

        var model = await modelResolver.GetDefaultRagModelAsync(cancellationToken);

        var charge = await pricingEngine.CalculateAsync(
            customerId, new TokenUsageInput(result.TokenCount, 0, 0), UsageFeature.Embedding, model.AiModelId, cancellationToken);

        var usageRecord = new UsageRecord
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            Feature = UsageFeature.Embedding,
            Model = model.Identifier,
            InputTokens = CreditGuard.ToInt(result.TokenCount),
            CachedTokens = 0,
            OutputTokens = 0,
            CostUsd = charge.CostUsd,
            FxRateUsed = charge.FxRateUsed,
            MultiplierUsed = charge.MultiplierUsed,
            FloorTomanUsed = charge.FloorTomanUsed,
            ChargeToman = charge.ChargeToman,
            CreatedAt = DateTime.Now
        };

        // One charge per document and chunk count: a retried upload response cannot bill twice.
        var outcome = await ledgerService.ChargeAsync(
            customerId, charge, usageRecord, $"embed:{document.Id:N}:{result.ChunkCount}", cancellationToken);

        if (outcome == ChargeOutcome.InsufficientBalance)
        {
            // The customer cannot pay for it: do not keep what they could not afford.
            context.RagDocuments.Remove(document);
            await context.SaveChangesAsync(cancellationToken);
            throw new InsufficientCreditException();
        }

        return RequestPriceDto.From(charge);
    }

    private static string ComputeSha256(Stream stream)
    {
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(stream);
        return Convert.ToHexString(hash);
    }
}
