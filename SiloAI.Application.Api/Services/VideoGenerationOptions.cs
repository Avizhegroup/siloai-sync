namespace SiloAI.Application.Api.Services;

/// <summary>Settings of video generation (section <c>VideoGeneration</c> of appsettings).</summary>
public class VideoGenerationOptions
{
    public const string SectionName = "VideoGeneration";

    /// <summary>
    /// Folder where input files and finished videos are kept. It must survive restarts (a volume when
    /// running in a container). Default: <c>App_Data/videos</c> next to the application.
    /// </summary>
    public string? StoragePath { get; set; }

    /// <summary>How often the background worker checks the jobs (seconds).</summary>
    public int PollIntervalSeconds { get; set; } = 5;

    /// <summary>The most jobs handled per check.</summary>
    public int BatchSize { get; set; } = 20;

    public string ResolveStoragePath()
        => string.IsNullOrWhiteSpace(StoragePath)
            ? Path.Combine(AppContext.BaseDirectory, "App_Data", "videos")
            : StoragePath;
}
