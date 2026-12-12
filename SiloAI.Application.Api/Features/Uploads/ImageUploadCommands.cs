using Microsoft.AspNetCore.Http;
using SiloAI.Application.Shared;
using SiloAI.Application.Shared.Features;

namespace SiloAI.Application.Api.Features;

/// <summary>multipart form of POST api/image-generation. Validated and converted by its handler.</summary>
public class GenerateImageFormCommand : IRequest<ImageGenerationResponse>
{
    public string? Prompt { get; set; }
    public string? Key { get; set; }
    public Guid? RequestId { get; set; }
    public List<IFormFile> Images { get; set; } = [];
}

public class GenerateImageFormCommandHandler(IMediator mediator)
    : IRequestHandler<GenerateImageFormCommand, ImageGenerationResponse>
{
    public async Task<ImageGenerationResponse> Handle(GenerateImageFormCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
            throw new BadRequestException("Prompt is required.");

        if (request.Images.Count > ImageUploadLimits.MaxImages)
            throw new BadRequestException($"At most {ImageUploadLimits.MaxImages} input images are allowed.");

        var images = new List<ImageGenerationInputImage>();
        foreach (var file in request.Images)
        {
            var (data, mediaType) = await ImageUploadLimits.ReadAsync(file, cancellationToken);
            images.Add(new ImageGenerationInputImage { Data = data, MediaType = mediaType });
        }

        // The caller (customer id) is stamped onto this command by the pipeline behavior.
        return await mediator.Send(new ImageGenerationCommand
        {
            Prompt = request.Prompt.Trim(),
            Images = images,
            Key = request.Key,
            RequestId = request.RequestId
        }, cancellationToken);
    }
}

/// <summary>multipart form of POST api/image-analysis.</summary>
public class AnalyzeImageFormCommand : IRequest<ImageAnalysisResponse>
{
    public string? Prompt { get; set; }
    public string? Key { get; set; }
    public Guid? RequestId { get; set; }
    public List<IFormFile> Images { get; set; } = [];
}

public class AnalyzeImageFormCommandHandler(IMediator mediator)
    : IRequestHandler<AnalyzeImageFormCommand, ImageAnalysisResponse>
{
    public async Task<ImageAnalysisResponse> Handle(AnalyzeImageFormCommand request, CancellationToken cancellationToken)
    {
        if (request.Images.Count == 0)
            throw new BadRequestException("At least one image is required.");

        if (request.Images.Count > ImageUploadLimits.MaxImages)
            throw new BadRequestException($"At most {ImageUploadLimits.MaxImages} images are allowed.");

        var images = new List<ImageAnalysisInputImage>();
        foreach (var file in request.Images)
        {
            var (data, mediaType) = await ImageUploadLimits.ReadAsync(file, cancellationToken);
            images.Add(new ImageAnalysisInputImage { Data = data, MediaType = mediaType });
        }

        return await mediator.Send(new ImageAnalysisCommand
        {
            Prompt = request.Prompt?.Trim(),
            Images = images,
            Key = request.Key,
            RequestId = request.RequestId
        }, cancellationToken);
    }
}

/// <summary>multipart form of POST api/image/ocr.</summary>
public class OcrFormCommand : IRequest<OcrResponse>
{
    public IFormFile? ImageData { get; set; }
    public string? MediaType { get; set; }
    public RagDocType DocType { get; set; }
    public string? Key { get; set; }
    public Guid? RequestId { get; set; }
}

public class OcrFormCommandHandler(IMediator mediator) : IRequestHandler<OcrFormCommand, OcrResponse>
{
    public async Task<OcrResponse> Handle(OcrFormCommand request, CancellationToken cancellationToken)
    {
        if (request.ImageData is null || request.ImageData.Length == 0)
            throw new BadRequestException("Image data is required.");

        using var ms = new MemoryStream();
        await request.ImageData.CopyToAsync(ms, cancellationToken);

        return await mediator.Send(new OcrCommand
        {
            ImageData = ms.ToArray(),
            MediaType = request.MediaType ?? string.Empty,
            DocType = request.DocType,
            Key = request.Key ?? string.Empty,
            RequestId = request.RequestId
        }, cancellationToken);
    }
}

/// <summary>multipart form of POST api/video-generation. Validated and converted by its handler.</summary>
public class SubmitVideoJobFormCommand : IRequest<VideoJobDto>
{
    public string? Prompt { get; set; }
    public int Seconds { get; set; }
    public string? Size { get; set; }
    public Guid? SourceJobId { get; set; }
    public Guid? RequestId { get; set; }
    public IFormFile? Image { get; set; }
    public IFormFile? Video { get; set; }
}

public class SubmitVideoJobFormCommandHandler(IMediator mediator)
    : IRequestHandler<SubmitVideoJobFormCommand, VideoJobDto>
{
    public async Task<VideoJobDto> Handle(SubmitVideoJobFormCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
            throw new BadRequestException("Prompt is required.");

        byte[]? image = null;
        byte[]? video = null;

        if (request.Image is { Length: > 0 } imageFile)
        {
            if (imageFile.Length > VideoGenerationRules.MaxImageBytes)
                throw new BadRequestException("حجم تصویر مرجع بیش از حد مجاز است.");

            using var ms = new MemoryStream();
            await imageFile.CopyToAsync(ms, cancellationToken);
            image = ms.ToArray();
        }

        if (request.Video is { Length: > 0 } videoFile)
        {
            if (videoFile.Length > VideoGenerationRules.MaxVideoBytes)
                throw new BadRequestException("حجم ویدئوی مرجع بیش از حد مجاز است.");

            using var ms = new MemoryStream();
            await videoFile.CopyToAsync(ms, cancellationToken);
            video = ms.ToArray();
        }

        // The caller (customer id, user name) is stamped onto this command by the pipeline behavior.
        return await mediator.Send(new SubmitVideoJobCommand
        {
            Prompt = request.Prompt.Trim(),
            Seconds = request.Seconds,
            Size = request.Size ?? string.Empty,
            SourceJobId = request.SourceJobId,
            RequestId = request.RequestId,
            ImageData = image,
            VideoData = video
        }, cancellationToken);
    }
}
