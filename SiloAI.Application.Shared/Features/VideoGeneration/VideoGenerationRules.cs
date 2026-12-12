using System.Text.RegularExpressions;

namespace SiloAI.Application.Shared.Features;

/// <summary>What a submit request carries, as the rules see it (no files, no database).</summary>
public sealed record VideoRequestFacts(
    string? Prompt,
    int Seconds,
    string? Size,
    bool HasImage,
    bool HasVideo,
    bool IsRemix,
    bool ModelSupportsImageInput,
    bool ModelSupportsVideoInput,
    IReadOnlyList<int> AllowedDurations,
    IReadOnlyList<string> AllowedSizes);

/// <summary>
/// Pure rules of video generation (no I/O), so every branch is unit tested; the handlers and the
/// background worker load the facts and apply them.
///
/// A video model entry (AI Models page) declares what the model accepts and offers: whether a
/// reference image (<c>SupportsImageInput</c>) or a source video (<c>SupportsVideoInput</c>) may be
/// sent, which durations and sizes exist, and the price per generated second. A request is accepted
/// only when it stays inside what its model declares.
/// </summary>
public static partial class VideoGenerationRules
{
    public const int MaxPromptLength = 4000;
    public const long MaxImageBytes = 10L * 1024 * 1024;
    public const long MaxVideoBytes = 100L * 1024 * 1024;
    public const int MaxDurationSeconds = 300;

    /// <summary>Status checks that may fail in a row before the job is given up.</summary>
    public const int MaxPollFailures = 5;

    /// <summary>A job still unfinished after this long is failed (the provider lost it).</summary>
    public static readonly TimeSpan MaxJobAge = TimeSpan.FromMinutes(60);

    public static readonly int[] DefaultDurations = [4, 8, 12];

    public static readonly string[] DefaultSizes = ["1280x720", "720x1280", "1792x1024", "1024x1792"];

    [GeneratedRegex(@"^\d{3,4}x\d{3,4}$")]
    private static partial Regex SizePattern();

    // ---------- the options a model entry offers ----------

    /// <summary>The durations a model offers; empty/absent means the standard list.</summary>
    public static IReadOnlyList<int> ParseDurations(string? raw)
    {
        var parsed = (raw ?? string.Empty)
            .Split([',', ';', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(part => int.TryParse(part, out var value) ? value : 0)
            .Where(value => value > 0 && value <= MaxDurationSeconds)
            .Distinct()
            .OrderBy(value => value)
            .ToList();

        return parsed.Count == 0 ? DefaultDurations : parsed;
    }

    /// <summary>The sizes a model offers; empty/absent means the standard list.</summary>
    public static IReadOnlyList<string> ParseSizes(string? raw)
    {
        var parsed = (raw ?? string.Empty)
            .Split([',', ';', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Trim().ToLowerInvariant())
            .Where(part => SizePattern().IsMatch(part))
            .Distinct()
            .ToList();

        return parsed.Count == 0 ? DefaultSizes : parsed;
    }

    /// <summary>A problem with the durations an admin typed (null when empty or fine).</summary>
    public static string? ValidateDurations(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var parts = raw.Split([',', ';', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries);

        foreach (var part in parts)
        {
            if (!int.TryParse(part, out var value) || value <= 0 || value > MaxDurationSeconds)
                return $"مدت «{part}» نامعتبر است؛ عدد صحیح بین ۱ و {MaxDurationSeconds} ثانیه وارد کنید (مثلاً 4,8,12).";
        }

        return null;
    }

    /// <summary>A problem with the sizes an admin typed (null when empty or fine).</summary>
    public static string? ValidateSizes(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var parts = raw.Split([',', ';', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries);

        foreach (var part in parts)
        {
            if (!SizePattern().IsMatch(part.Trim().ToLowerInvariant()))
                return $"اندازه «{part}» نامعتبر است؛ به شکل عرضxارتفاع وارد کنید (مثلاً 1280x720).";
        }

        return null;
    }

    /// <summary>The canonical stored form ("4,8,12"), or null for the standard list.</summary>
    public static string? NormalizeDurations(string? raw)
        => string.IsNullOrWhiteSpace(raw) ? null : string.Join(",", ParseDurations(raw));

    /// <summary>The canonical stored form ("1280x720,720x1280"), or null for the standard list.</summary>
    public static string? NormalizeSizes(string? raw)
        => string.IsNullOrWhiteSpace(raw) ? null : string.Join(",", ParseSizes(raw));

    // ---------- a submit request ----------

    /// <summary>
    /// The first problem with a request (a Farsi message), or null when it can be submitted. Inputs
    /// must be declared by the model; a remix, an uploaded image and an uploaded video are mutually
    /// exclusive (a provider takes one reference).
    /// </summary>
    public static string? ValidateRequest(VideoRequestFacts f)
    {
        if (string.IsNullOrWhiteSpace(f.Prompt))
            return "متن درخواست ویدئو الزامی است.";

        if (f.Prompt.Trim().Length > MaxPromptLength)
            return $"طول متن درخواست نباید بیشتر از {MaxPromptLength} نویسه باشد.";

        if (!f.AllowedDurations.Contains(f.Seconds))
            return $"مدت {f.Seconds} ثانیه برای این مدل مجاز نیست؛ مدت‌های مجاز: {string.Join("، ", f.AllowedDurations)}.";

        if (string.IsNullOrWhiteSpace(f.Size) || !f.AllowedSizes.Contains(f.Size.Trim().ToLowerInvariant()))
            return $"اندازه‌ی «{f.Size}» برای این مدل مجاز نیست؛ اندازه‌های مجاز: {string.Join("، ", f.AllowedSizes)}.";

        var references = (f.HasImage ? 1 : 0) + (f.HasVideo ? 1 : 0) + (f.IsRemix ? 1 : 0);

        if (references > 1)
            return "فقط یکی از «تصویر مرجع»، «ویدئوی مرجع» یا «ساخت مجدد از ویدئوی قبلی» را می‌توان همراه متن فرستاد.";

        if (f.HasImage && !f.ModelSupportsImageInput)
            return "این مدل تصویر ورودی را پشتیبانی نمی‌کند.";

        if ((f.HasVideo || f.IsRemix) && !f.ModelSupportsVideoInput)
            return "این مدل ویدئوی ورودی را پشتیبانی نمی‌کند.";

        return null;
    }

    /// <summary>The model must be of the video kind and active enough to be used.</summary>
    public static string? ValidateModel(AiModelKind kind)
        => kind == AiModelKind.VideoGeneration
            ? null
            : "مدل تخصیص‌داده‌شده به قابلیت «تولید ویدئو» از نوع مدل تولید ویدئو نیست؛ آن را در صفحه‌ی مدل‌های هوش مصنوعی تنظیم کنید.";

    // ---------- the provider's progress ----------

    /// <summary>
    /// Maps a provider status word to a job status. Unknown words keep the job in progress (the next
    /// poll decides) rather than failing it.
    /// </summary>
    public static VideoJobStatus MapProviderStatus(string? status)
        => (status ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "completed" or "succeeded" or "success" or "done" or "complete" => VideoJobStatus.Completed,
            "failed" or "error" or "cancelled" or "canceled" or "expired" or "rejected" => VideoJobStatus.Failed,
            _ => VideoJobStatus.InProgress
        };

    /// <summary>Progress as a 0–100 integer (providers send a number, a fraction or nothing).</summary>
    public static int NormalizeProgress(double? reported)
    {
        if (reported is null || double.IsNaN(reported.Value))
            return 0;

        var value = reported.Value <= 1.0 && reported.Value > 0 ? reported.Value * 100 : reported.Value;

        return (int)Math.Clamp(Math.Round(value), 0, 100);
    }

    /// <summary>The seconds that are billed: what the provider reports it produced, else what was asked for.</summary>
    public static decimal BilledSeconds(decimal? reportedSeconds, int requestedSeconds)
        => reportedSeconds is > 0 ? reportedSeconds.Value : Math.Max(0, requestedSeconds);

    /// <summary>A job that has been unfinished for too long is lost.</summary>
    public static bool IsExpired(DateTime createdAt, DateTime now) => now - createdAt > MaxJobAge;

    /// <summary>Counts a failed status check; true when the job should now be given up.</summary>
    public static bool ShouldGiveUp(int pollFailuresAfterThisOne) => pollFailuresAfterThisOne >= MaxPollFailures;

    // ---------- who can see a job ----------

    /// <summary>
    /// An admin sees every job; a customer's key only the jobs of its own customer (an admin's
    /// customer-less jobs are never visible to a customer).
    /// </summary>
    public static bool CanAccess(bool isAdmin, int? callerCustomerId, int? jobCustomerId)
        => isAdmin || (callerCustomerId.HasValue && jobCustomerId == callerCustomerId);

    // ---------- files ----------

    /// <summary>The content type of a video file by its first bytes (never by the declared type), or null.</summary>
    public static string? DetectVideoType(ReadOnlySpan<byte> head)
    {
        if (head.Length >= 4 && head[0] == 0x1A && head[1] == 0x45 && head[2] == 0xDF && head[3] == 0xA3)
            return "video/webm";

        if (head.Length >= 12 && head[4] == (byte)'f' && head[5] == (byte)'t' && head[6] == (byte)'y' && head[7] == (byte)'p')
        {
            // "ftyp" + brand: "qt  " is QuickTime, everything else is the MP4 family.
            return head[8] == (byte)'q' && head[9] == (byte)'t' ? "video/quicktime" : "video/mp4";
        }

        return null;
    }

    public static string Extension(string? contentType) => contentType switch
    {
        "video/webm" => ".webm",
        "video/quicktime" => ".mov",
        "image/png" => ".png",
        "image/jpeg" => ".jpg",
        "image/webp" => ".webp",
        _ => ".mp4"
    };

    /// <summary>The download name of a finished video.</summary>
    public static string DownloadName(Guid jobId, DateTime createdAt, string? contentType)
        => $"video-{createdAt:yyyyMMdd-HHmmss}-{jobId.ToString("N")[..8]}{Extension(contentType)}";
}
