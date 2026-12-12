namespace SiloAI.Application.Api.Features;

internal static class VideoJobMapping
{
    public static VideoJobDto ToDto(VideoGenerationJob job) => new()
    {
        Id = job.Id,
        Status = job.Status,
        Progress = job.Progress,
        Prompt = job.Prompt,
        ModelIdentifier = job.ModelIdentifier,
        Seconds = job.Seconds,
        Size = job.Size,
        SourceJobId = job.SourceJobId,
        Error = job.Error,
        HasVideo = job.Status == VideoJobStatus.Completed && job.OutputFile != null,
        OutputBytes = job.OutputBytes,
        ActualSeconds = job.ActualSeconds,
        ChargeToman = job.ChargeToman,
        CostUsd = job.CostUsd,
        CreatedAt = job.CreatedAt,
        CompletedAt = job.CompletedAt
    };
}
