using SiloAI.Agent.VideoGeneration;
using SiloAI.Application.Shared.Contracts.Financial;

namespace SiloAI.Application.Api.Services;

/// <summary>
/// Advances one video job by one step: send it to the provider, check on it, or store the finished
/// video and bill it. Every step is safe to repeat (the worker may run it again after a crash): the
/// charge has an idempotency key and an already stored video is not downloaded twice.
/// </summary>
public interface IVideoJobProcessor
{
    Task ProcessAsync(Guid jobId, CancellationToken cancellationToken);
}

public class VideoJobProcessor(
    AiApiContext context,
    IVideoBackend backend,
    IVideoFileStore store,
    IPricingEngine pricingEngine,
    ICreditLedgerService ledgerService) : IVideoJobProcessor
{
    public async Task ProcessAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var job = await context.VideoGenerationJobs.FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken);

        if (job is null || job.Status is VideoJobStatus.Completed or VideoJobStatus.Failed)
            return;

        var now = DateTime.Now;

        try
        {
            if (VideoGenerationRules.IsExpired(job.CreatedAt, now))
            {
                Fail(job, "زمان تولید ویدئو به پایان رسید و نتیجه‌ای از سرویس دریافت نشد.");
            }
            else if (job.Status == VideoJobStatus.Queued)
            {
                if (backend.UsesProviderDefaults)
                {
                    if (job.CustomerId is not null || job.Seconds != 0 || !string.IsNullOrEmpty(job.Size) ||
                        job.SourceProviderVideoId is not null || job.InputImageFile is not null || job.InputVideoFile is not null)
                    {
                        Fail(job, "این درخواست با تنظیمات فعلی سرویس ویدئو سازگار نیست؛ درخواست جدیدی ثبت کنید.");
                    }
                    else
                    {
                        job.Status = VideoJobStatus.InProgress;
                        job.UpdatedAt = DateTime.Now;
                        await context.SaveChangesAsync(cancellationToken);
                        await SendAsync(job, cancellationToken);
                    }
                }
                else if (job.Seconds == 0 || string.IsNullOrEmpty(job.Size))
                {
                    Fail(job, "این درخواست با تنظیمات فعلی سرویس ویدئو سازگار نیست؛ درخواست جدیدی ثبت کنید.");
                }
                else
                {
                    await SendAsync(job, cancellationToken);
                }
            }
            else if (job.ProviderVideoId is null && backend.UsesProviderDefaults)
            {
                Fail(job, "نتیجهٔ درخواست ویدئو دریافت نشد؛ ممکن است سرویس آن را ساخته و هزینه دریافت کرده باشد. پیش از تلاش مجدد هزینه را بررسی کنید.");
            }
            else
            {
                await CheckAsync(job, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            job.PollFailures++;
            job.Error = Truncate(ex.Message, 900);

            if (backend.UsesProviderDefaults && job.Status == VideoJobStatus.InProgress && job.ProviderVideoId is null)
                Fail(job, job.Error + " ممکن است سرویس درخواست را پردازش و هزینه دریافت کرده باشد؛ پیش از تلاش مجدد بررسی کنید.");
            else if (VideoGenerationRules.ShouldGiveUp(job.PollFailures))
                Fail(job, job.Error);
        }

        job.UpdatedAt = DateTime.Now;

        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Queued → the provider: create (with the stored reference) or remix.</summary>
    private async Task SendAsync(VideoGenerationJob job, CancellationToken cancellationToken)
    {
        VideoBackendJob started;

        if (job.SourceProviderVideoId is { } source)
        {
            started = await backend.RemixAsync(source, job.Prompt, cancellationToken);
        }
        else
        {
            started = await backend.CreateAsync(
                job.ModelIdentifier, job.Prompt, job.Seconds, job.Size, await LoadReferenceAsync(job, cancellationToken), cancellationToken);
        }

        job.ProviderVideoId = started.Id;
        job.Status = VideoJobStatus.InProgress;
        job.Progress = VideoGenerationRules.NormalizeProgress(started.Progress);
        job.PollFailures = 0;
        job.Error = null;

        // The inputs were only needed to send the job.
        store.Delete(job.InputImageFile);
        store.Delete(job.InputVideoFile);
        job.InputImageFile = null;
        job.InputVideoFile = null;
    }

    private async Task<VideoInputFile?> LoadReferenceAsync(VideoGenerationJob job, CancellationToken cancellationToken)
    {
        if (job.InputImageFile is { } image)
            return new VideoInputFile(await store.ReadAsync(image, cancellationToken), job.InputImageContentType ?? "image/png", image);

        if (job.InputVideoFile is { } video)
            return new VideoInputFile(await store.ReadAsync(video, cancellationToken), job.InputVideoContentType ?? "video/mp4", video);

        return null;
    }

    /// <summary>InProgress → ask the provider; when done store and bill; when failed give up.</summary>
    private async Task CheckAsync(VideoGenerationJob job, CancellationToken cancellationToken)
    {
        // A previous attempt may have stored the video and failed while billing: do not download again.
        if (job.OutputFile is not null)
        {
            await FinishAsync(job, null, cancellationToken);
            return;
        }

        var state = await backend.GetAsync(
            job.ProviderVideoId ?? throw new InvalidOperationException("The job has no provider id."), cancellationToken);

        switch (VideoGenerationRules.MapProviderStatus(state.Status))
        {
            case VideoJobStatus.Failed:
                Fail(job, state.Error ?? "سرویس تولید ویدئو درخواست را رد کرد یا با خطا مواجه شد.");
                break;

            case VideoJobStatus.Completed:
                await FinishAsync(job, state.Seconds, cancellationToken);
                break;

            default:
                job.Progress = Math.Max(job.Progress, VideoGenerationRules.NormalizeProgress(state.Progress));
                job.PollFailures = 0;
                job.Error = null;
                break;
        }
    }

    private async Task FinishAsync(VideoGenerationJob job, decimal? reportedSeconds, CancellationToken cancellationToken)
    {
        if (job.OutputFile is null)
            await DownloadAsync(job, cancellationToken);

        if (job.OutputFile is null)
            return; // the download was refused (job already failed)

        if (job.CustomerId is { } customerId && job.ChargeToman is null)
        {
            if (!await BillAsync(job, customerId, reportedSeconds, cancellationToken))
            {
                store.Delete(job.OutputFile);
                job.OutputFile = null;
                job.OutputContentType = null;
                job.OutputBytes = null;

                Fail(job, "اعتبار مشتری برای پرداخت هزینه‌ی این ویدئو کافی نبود؛ ویدئو نگهداری نشد.");
                return;
            }
        }
        else if (reportedSeconds is > 0 || job.Seconds > 0)
        {
            job.ActualSeconds ??= VideoGenerationRules.BilledSeconds(reportedSeconds, job.Seconds);
        }

        job.Status = VideoJobStatus.Completed;
        job.Progress = 100;
        job.Error = null;
        job.PollFailures = 0;
        job.CompletedAt = DateTime.Now;
    }

    private async Task DownloadAsync(VideoGenerationJob job, CancellationToken cancellationToken)
    {
        var name = $"{job.Id:N}.mp4";

        await using (var output = store.OpenWrite(name))
        {
            await backend.DownloadAsync(job.ProviderVideoId!, output, cancellationToken);
        }

        // Trust the bytes, not the provider: what is stored must really be a video.
        var head = new byte[16];
        int read;

        await using (var check = store.OpenRead(name) ?? throw new InvalidOperationException("The downloaded video is missing."))
        {
            read = await check.ReadAsync(head.AsMemory(), cancellationToken);
        }

        var contentType = VideoGenerationRules.DetectVideoType(head.AsSpan(0, read));

        if (contentType is null)
        {
            store.Delete(name);
            Fail(job, "فایل دریافتی از سرویس، ویدئوی معتبر نبود.");
            return;
        }

        job.OutputFile = name;
        job.OutputContentType = contentType;
        job.OutputBytes = store.SizeOf(name);
    }

    private async Task<bool> BillAsync(
        VideoGenerationJob job, int customerId, decimal? reportedSeconds, CancellationToken cancellationToken)
    {
        var seconds = VideoGenerationRules.BilledSeconds(reportedSeconds, job.Seconds);

        var charge = await pricingEngine.CalculateAsync(
            customerId,
            new TokenUsageInput(0, 0, 0, VideoSeconds: seconds, VideoSize: job.Size),
            UsageFeature.VideoGeneration, job.AiModelId, cancellationToken);

        var usageRecord = new UsageRecord
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            Feature = UsageFeature.VideoGeneration,
            Model = job.ModelIdentifier,
            VideoSeconds = seconds,
            CostUsd = charge.CostUsd,
            FxRateUsed = charge.FxRateUsed,
            MultiplierUsed = charge.MultiplierUsed,
            FloorTomanUsed = charge.FloorTomanUsed,
            ChargeToman = charge.ChargeToman,
            ConversationId = null,
            CreatedAt = DateTime.Now
        };

        // One charge per job: running this step again after a crash can never bill twice.
        var outcome = await ledgerService.ChargeAsync(
            customerId, charge, usageRecord, $"videogen:{job.Id:N}", cancellationToken);

        if (outcome == ChargeOutcome.InsufficientBalance)
            return false;

        job.ActualSeconds = seconds;
        job.CostUsd = charge.CostUsd;
        job.ChargeToman = charge.ChargeToman;

        return true;
    }

    private void Fail(VideoGenerationJob job, string? error)
    {
        job.Status = VideoJobStatus.Failed;
        job.Error = Truncate(error ?? "تولید ویدئو ناموفق بود.", 900);
        job.CompletedAt = DateTime.Now;

        // Nothing is billed for a failed job, and its inputs are no longer needed.
        store.Delete(job.InputImageFile);
        store.Delete(job.InputVideoFile);
        job.InputImageFile = null;
        job.InputVideoFile = null;
    }

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n];
}
