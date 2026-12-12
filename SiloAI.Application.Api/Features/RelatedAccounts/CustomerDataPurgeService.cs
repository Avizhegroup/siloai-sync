using Microsoft.EntityFrameworkCore;
using SiloAI.Application.Api.Services;
using SiloAI.Application.Shared;
using SiloAI.Application.Shared.Features;
using SiloAI.Domains;
namespace SiloAI.Application.Api.Features;

/// <summary>
/// Removes the RAG data a customer owns (the documents private to its related accounts with their
/// chunks, the instructions limited to it, its related accounts and its video jobs with their files; workspace documents stay) in batches so locks stay short. Used when a customer is deleted. Usage and ledger rows
/// are financial records and are not touched here.
/// </summary>
public interface ICustomerDataPurgeService
{
    Task PurgeAsync(int customerId, CancellationToken cancellationToken);
}

public sealed class CustomerDataPurgeService(AiApiContext context, IVideoFileStore videoStore) : ICustomerDataPurgeService
{
    private const int BatchSize = 500;

    public async Task PurgeAsync(int customerId, CancellationToken cancellationToken)
    {
        // Documents belong to the workspace and stay; only the ones private to this customer's related
        // accounts go with the customer (the accounts are about to be removed).
        var accountIds = await context.CustomerRelatedAccounts
            .Where(a => a.CustomerId == customerId)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        while (accountIds.Count > 0)
        {
            var ids = await context.RagDocuments
                .Where(d => d.RelatedAccountId != null && accountIds.Contains(d.RelatedAccountId.Value))
                .Select(d => d.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            if (ids.Count == 0)
                break;

            // Chunks hold the vectors; remove them explicitly before their documents.
            await context.RagDocumentChunks
                .Where(c => ids.Contains(c.DocumentId))
                .ExecuteDeleteAsync(cancellationToken);

            await context.RagDocuments
                .Where(d => ids.Contains(d.Id))
                .ExecuteDeleteAsync(cancellationToken);
        }

        // Instructions limited to this customer go too; the workspace-wide ones are not its own.
        await context.RagInstructions
            .Where(i => i.CustomerId == customerId)
            .ExecuteDeleteAsync(cancellationToken);

        await context.CustomerRelatedAccounts
            .Where(a => a.CustomerId == customerId)
            .ExecuteDeleteAsync(cancellationToken);

        // The customer's video jobs go with their files (inputs and finished videos).
        var jobs = await context.VideoGenerationJobs
            .Where(j => j.CustomerId == customerId)
            .Select(j => new { j.Id, j.OutputFile, j.InputImageFile, j.InputVideoFile })
            .ToListAsync(cancellationToken);

        foreach (var job in jobs)
        {
            videoStore.Delete(job.OutputFile);
            videoStore.Delete(job.InputImageFile);
            videoStore.Delete(job.InputVideoFile);
        }

        await context.VideoGenerationJobs
            .Where(j => j.CustomerId == customerId)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
