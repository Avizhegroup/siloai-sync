using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SiloAI.Application.Api.Services;

/// <summary>
/// Advances every unfinished video job a little on each tick: sends queued jobs to the provider,
/// checks the ones in progress, stores and bills the finished ones. Jobs live in the database, so a
/// restart simply resumes them. Run a single instance of the API (two workers would both poll).
/// </summary>
public sealed class VideoGenerationWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<VideoGenerationOptions> options,
    ILogger<VideoGenerationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var delay = TimeSpan.FromSeconds(Math.Max(1, options.Value.PollIntervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await TickAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Video generation worker tick failed.");
            }

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    internal async Task TickAsync(CancellationToken cancellationToken)
    {
        List<Guid> ids;

        using (var scope = scopeFactory.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AiApiContext>();

            ids = await context.VideoGenerationJobs
                .AsNoTracking()
                .Where(j => j.Status == VideoJobStatus.Queued || j.Status == VideoJobStatus.InProgress)
                .OrderBy(j => j.CreatedAt)
                .Select(j => j.Id)
                .Take(Math.Max(1, options.Value.BatchSize))
                .ToListAsync(cancellationToken);
        }

        foreach (var id in ids)
        {
            // A fresh scope (and DbContext) per job: one job's failure never taints another.
            using var scope = scopeFactory.CreateScope();

            try
            {
                await scope.ServiceProvider.GetRequiredService<IVideoJobProcessor>().ProcessAsync(id, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Video job {JobId} could not be processed.", id);
            }
        }
    }
}
