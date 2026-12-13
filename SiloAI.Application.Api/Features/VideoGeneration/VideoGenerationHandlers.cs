using SiloAI.Agent.ImageGeneration;
using SiloAI.Agent.VideoGeneration;
using SiloAI.Application.Api.Services;
using SiloAI.Application.Shared.Contracts.AiModels;

namespace SiloAI.Application.Api.Features;

/// <summary>What the model assigned to video generation accepts and offers (so the page shows only valid choices).</summary>
public class GetVideoOptionsQueryHandler(IAiModelResolver modelResolver, AiApiContext context, IVideoBackend backend)
    : IRequestHandler<GetVideoOptionsQuery, VideoOptionsDto>
{
    public async Task<VideoOptionsDto> Handle(GetVideoOptionsQuery request, CancellationToken cancellationToken)
    {
        var model = await modelResolver.ResolveAsync(request.CustomerId, UsageFeature.VideoGeneration, cancellationToken);

        var invalid = VideoGenerationRules.ValidateModel(model.Kind);

        if (invalid is not null)
            throw new BadRequestException(invalid);

        var name = await context.AiModels
            .AsNoTracking()
            .Where(m => m.Id == model.AiModelId)
            .Select(m => m.Name)
            .FirstOrDefaultAsync(cancellationToken);

        var sizes = VideoGenerationRules.ParseSizes(model.VideoSizes);

        return new VideoOptionsDto
        {
            ModelName = name ?? model.Identifier,
            UsesProviderDefaults = backend.UsesProviderDefaults,
            Durations = backend.UsesProviderDefaults ? [] : [.. VideoGenerationRules.ParseDurations(model.VideoDurations)],
            Sizes = backend.UsesProviderDefaults ? [] : [.. sizes],
            SupportsImageInput = !backend.UsesProviderDefaults && model.SupportsImageInput,
            SupportsVideoInput = !backend.UsesProviderDefaults && model.SupportsVideoInput,
            SupportsVideoUpload = model.SupportsVideoInput && backend.AcceptsUploadedVideo,
            PricePerVideoSecondUsd = backend.UsesProviderDefaults ? 0 : model.PricePerVideoSecondUsd,
            SizePrices = backend.UsesProviderDefaults ? new() : sizes.ToDictionary(
                size => size,
                size => VideoGenerationRules.PriceFor(model.VideoPrices, size, model.PricePerVideoSecondUsd)),
            MaxImageBytes = VideoGenerationRules.MaxImageBytes,
            MaxVideoBytes = VideoGenerationRules.MaxVideoBytes
        };
    }
}

/// <summary>Validates a video request against its model entry, stores the inputs and queues the job.</summary>
public class SubmitVideoJobCommandHandler(
    AiApiContext context,
    IAiModelResolver modelResolver,
    ICreditLedgerService ledgerService,
    IVideoFileStore store,
    ICustomerContext caller,
    IVideoBackend backend) : IRequestHandler<SubmitVideoJobCommand, VideoJobDto>
{
    public async Task<VideoJobDto> Handle(SubmitVideoJobCommand request, CancellationToken cancellationToken)
    {
        // A retried submit (same request id, same customer) returns the job already created.
        if (request.RequestId is { } requestId)
        {
            var existing = await context.VideoGenerationJobs
                .AsNoTracking()
                .FirstOrDefaultAsync(j => j.RequestId == requestId && j.CustomerId == request.CustomerId, cancellationToken);

            if (existing is not null)
                return VideoJobMapping.ToDto(existing);
        }

        if (backend.UsesProviderDefaults && (!caller.IsAdmin || request.CustomerId is not null))
            throw new BadRequestException("تولید ویدئو با این سرویس در حال حاضر فقط برای مدیر و بدون کسر از اعتبار مشتری فعال است.");

        var model = await modelResolver.ResolveAsync(request.CustomerId, UsageFeature.VideoGeneration, cancellationToken);

        var notVideo = VideoGenerationRules.ValidateModel(model.Kind);

        if (notVideo is not null)
            throw new BadRequestException(notVideo);

        string? sourceProviderVideoId = null;

        if (request.SourceJobId is { } sourceJobId)
        {
            var source = await context.VideoGenerationJobs
                .AsNoTracking()
                .FirstOrDefaultAsync(j => j.Id == sourceJobId, cancellationToken);

            // A job of someone else looks exactly like a job that does not exist.
            if (source is null || !VideoGenerationRules.CanAccess(caller.IsAdmin, caller.CustomerId, source.CustomerId))
                throw new NotFoundException("ویدئوی مبدأ یافت نشد.");

            if (source.Status != VideoJobStatus.Completed || string.IsNullOrWhiteSpace(source.ProviderVideoId))
                throw new BadRequestException("فقط از ویدئوی تکمیل‌شده می‌توان نسخه‌ی جدید ساخت.");

            sourceProviderVideoId = source.ProviderVideoId;
        }

        var hasImage = request.ImageData is { Length: > 0 };
        var hasVideo = request.VideoData is { Length: > 0 };

        var invalid = VideoGenerationRules.ValidateRequest(new VideoRequestFacts(
            request.Prompt, request.Seconds, request.Size,
            hasImage, hasVideo, request.SourceJobId.HasValue,
            model.SupportsImageInput, model.SupportsVideoInput,
            VideoGenerationRules.ParseDurations(model.VideoDurations),
            VideoGenerationRules.ParseSizes(model.VideoSizes), backend.UsesProviderDefaults));

        if (invalid is not null)
            throw new BadRequestException(invalid);

        // The provider request may not be able to carry a video file (a JSON request cannot): say so
        // now instead of failing the job later. Remixing an earlier video is always possible.
        if (hasVideo && !backend.AcceptsUploadedVideo)
            throw new BadRequestException("این سرویس ارسال فایل ویدئوی مرجع را پشتیبانی نمی‌کند؛ از «ساخت مجدد از ویدئوی قبلی» استفاده کنید.");

        string? imageType = null;
        string? videoType = null;

        if (hasImage)
        {
            if (request.ImageData!.Length > VideoGenerationRules.MaxImageBytes)
                throw new BadRequestException("حجم تصویر مرجع بیش از حد مجاز است.");

            imageType = ImageFormat.Detect(request.ImageData)
                ?? throw new BadRequestException("تصویر مرجع باید PNG، JPEG یا WebP باشد.");
        }

        if (hasVideo)
        {
            if (request.VideoData!.Length > VideoGenerationRules.MaxVideoBytes)
                throw new BadRequestException("حجم ویدئوی مرجع بیش از حد مجاز است.");

            videoType = VideoGenerationRules.DetectVideoType(request.VideoData)
                ?? throw new BadRequestException("ویدئوی مرجع باید MP4، WebM یا MOV باشد.");
        }

        // The customer must be able to pay before the (slow, costly) render starts; the charge itself
        // happens when the finished video is stored.
        await ledgerService.EnsureCreditAsync(request.CustomerId, cancellationToken);

        var now = DateTime.Now;
        var jobId = Guid.NewGuid();

        var job = new VideoGenerationJob
        {
            Id = jobId,
            CustomerId = request.CustomerId,
            OwnerKey = string.IsNullOrWhiteSpace(request.Username) ? "unknown" : request.Username!.Trim(),
            AiModelId = model.AiModelId,
            ModelIdentifier = model.Identifier,
            Prompt = request.Prompt.Trim(),
            Seconds = request.Seconds,
            Size = request.Size.Trim().ToLowerInvariant(),
            Status = VideoJobStatus.Queued,
            SourceJobId = request.SourceJobId,
            SourceProviderVideoId = sourceProviderVideoId,
            RequestId = request.RequestId,
            CreatedAt = now,
            UpdatedAt = now
        };

        if (hasImage)
        {
            job.InputImageFile = $"{jobId:N}.in-image{VideoGenerationRules.Extension(imageType)}";
            job.InputImageContentType = imageType;
            await store.SaveAsync(job.InputImageFile, request.ImageData!, cancellationToken);
        }

        if (hasVideo)
        {
            job.InputVideoFile = $"{jobId:N}.in-video{VideoGenerationRules.Extension(videoType)}";
            job.InputVideoContentType = videoType;
            await store.SaveAsync(job.InputVideoFile, request.VideoData!, cancellationToken);
        }

        context.VideoGenerationJobs.Add(job);
        await context.SaveChangesAsync(cancellationToken);

        return VideoJobMapping.ToDto(job);
    }
}

public class GetVideoJobsQueryHandler(AiApiContext context, ICustomerContext caller)
    : IRequestHandler<GetVideoJobsQuery, List<VideoJobDto>>
{
    public async Task<List<VideoJobDto>> Handle(GetVideoJobsQuery request, CancellationToken cancellationToken)
    {
        var query = context.VideoGenerationJobs.AsNoTracking();

        // An admin sees every job; a customer's key only its customer's.
        if (!caller.IsAdmin)
        {
            var customerId = caller.CustomerId;
            query = query.Where(j => j.CustomerId == customerId);
        }

        var jobs = await query
            .OrderByDescending(j => j.CreatedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        return jobs.Select(VideoJobMapping.ToDto).ToList();
    }
}

public class GetVideoJobQueryHandler(AiApiContext context, ICustomerContext caller)
    : IRequestHandler<GetVideoJobQuery, VideoJobDto?>
{
    public async Task<VideoJobDto?> Handle(GetVideoJobQuery request, CancellationToken cancellationToken)
    {
        var job = await context.VideoGenerationJobs
            .AsNoTracking()
            .FirstOrDefaultAsync(j => j.Id == request.Id, cancellationToken);

        return job is not null && VideoGenerationRules.CanAccess(caller.IsAdmin, caller.CustomerId, job.CustomerId)
            ? VideoJobMapping.ToDto(job)
            : null;
    }
}

public class DeleteVideoJobCommandHandler(AiApiContext context, IVideoFileStore store, ICustomerContext caller)
    : IRequestHandler<DeleteVideoJobCommand, bool>
{
    public async Task<bool> Handle(DeleteVideoJobCommand request, CancellationToken cancellationToken)
    {
        var job = await context.VideoGenerationJobs.FirstOrDefaultAsync(j => j.Id == request.Id, cancellationToken);

        if (job is null || !VideoGenerationRules.CanAccess(caller.IsAdmin, caller.CustomerId, job.CustomerId))
            return false;

        store.Delete(job.OutputFile);
        store.Delete(job.InputImageFile);
        store.Delete(job.InputVideoFile);

        context.VideoGenerationJobs.Remove(job);
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }
}

/// <summary>The finished video of a job, ready to be streamed.</summary>
public sealed class VideoContentResult(Stream stream, string contentType, string downloadName)
{
    public Stream Stream { get; } = stream;
    public string ContentType { get; } = contentType;
    public string DownloadName { get; } = downloadName;
}

public class GetVideoJobContentQuery : IRequest<VideoContentResult?>
{
    public Guid Id { get; set; }
}

public class GetVideoJobContentQueryHandler(AiApiContext context, IVideoFileStore store, ICustomerContext caller)
    : IRequestHandler<GetVideoJobContentQuery, VideoContentResult?>
{
    public async Task<VideoContentResult?> Handle(GetVideoJobContentQuery request, CancellationToken cancellationToken)
    {
        var job = await context.VideoGenerationJobs
            .AsNoTracking()
            .FirstOrDefaultAsync(j => j.Id == request.Id, cancellationToken);

        if (job is null
            || job.Status != VideoJobStatus.Completed
            || job.OutputFile is null
            || !VideoGenerationRules.CanAccess(caller.IsAdmin, caller.CustomerId, job.CustomerId))
        {
            return null;
        }

        var stream = store.OpenRead(job.OutputFile);

        return stream is null
            ? null
            : new VideoContentResult(
                stream,
                job.OutputContentType ?? "video/mp4",
                VideoGenerationRules.DownloadName(job.Id, job.CreatedAt, job.OutputContentType));
    }
}
