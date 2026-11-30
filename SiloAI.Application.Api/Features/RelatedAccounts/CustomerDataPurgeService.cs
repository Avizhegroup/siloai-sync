using Microsoft.EntityFrameworkCore;
using SiloAI.Application.Shared;
using SiloAI.Application.Shared.Features;
using SiloAI.Domains;
namespace SiloAI.Application.Api.Features;

/// <summary>
/// Removes the RAG data a customer owns (documents with their chunks, instructions, related
/// accounts) in batches so locks stay short. Used when a customer is deleted. Usage and ledger rows
/// are financial records and are not touched here.
/// </summary>
public interface ICustomerDataPurgeService
{
    Task PurgeAsync(int customerId, CancellationToken cancellationToken);
}

public sealed class CustomerDataPurgeService(AiApiContext context) : ICustomerDataPurgeService
{
    private const int BatchSize = 500;

    public async Task PurgeAsync(int customerId, CancellationToken cancellationToken)
    {
        while (true)
        {
            var ids = await context.RagDocuments
                .Where(d => d.CustomerId == customerId)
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

        await context.RagInstructions
            .Where(i => i.CustomerId == customerId)
            .ExecuteDeleteAsync(cancellationToken);

        await context.CustomerRelatedAccounts
            .Where(a => a.CustomerId == customerId)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
