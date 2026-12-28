using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using SiloAI.Application.Shared;
using System.Globalization;
using System.Net.Http.Headers;
using Telerik.Blazor;

namespace SiloAI.UI.Pages;

public partial class VideoGeneration
{
    private const string ModeNone = "none";
    private const string ModeImage = "image";
    private const string ModeVideo = "video";
    private const string ModeRemix = "remix";
    private const string PlayerId = "vidgen-player";

    private static readonly TimeSpan PollEvery = TimeSpan.FromSeconds(4);

    public sealed record ModeItem(string Key, string Text);

    [Inject] public AiApiClient ApiClient { get; set; } = default!;
    [Inject] public IJSRuntime Js { get; set; } = default!;

    [CascadingParameter] public TelerikNotification Notification { get; set; } = default!;
    [CascadingParameter] public DialogFactory Dialog { get; set; } = default!;

    private VideoOptionsDto? _options;
    private string? _optionsError;
    private List<VideoJobDto> _jobs = new();

    private string _prompt = string.Empty;
    private int _seconds;
    private string _size = string.Empty;
    private string _mode = ModeNone;
    private IBrowserFile? _imageFile;
    private IBrowserFile? _videoFile;
    private Guid? _sourceJobId;

    private bool _isLoading = true;
    private bool _isSending;
    private bool _isBusy;
    private bool _disposed;
    private Guid? _playingId;
    private Timer? _timer;

    private VideoJobDto? PlayingJob => _playingId is { } id ? _jobs.FirstOrDefault(j => j.Id == id) : null;

    private List<VideoJobDto> CompletedJobs => _jobs.Where(j => j.HasVideo).ToList();

    /// <summary>The reference inputs the assigned model accepts (always "none").</summary>
    private List<ModeItem> ModeOptions
    {
        get
        {
            var modes = new List<ModeItem> { new(ModeNone, "بدون ورودی مرجع") };

            if (_options?.SupportsImageInput == true)
                modes.Add(new ModeItem(ModeImage, "تصویر مرجع"));

            if (_options?.SupportsVideoUpload == true)
                modes.Add(new ModeItem(ModeVideo, "ویدئوی مرجع"));

            if (_options?.SupportsVideoInput == true)
                modes.Add(new ModeItem(ModeRemix, "ساخت مجدد از یک ویدئوی ساخته‌شده"));

            return modes;
        }
    }

    /// <summary>The price per second of the chosen size (its own resolution price, else the model's default).</summary>
    private decimal PricePerSecondUsd
        => _options is not null && _options.SizePrices.TryGetValue(_size, out var price) ? price : _options?.PricePerVideoSecondUsd ?? 0m;

    private decimal EstimatedCostUsd => PricePerSecondUsd * Math.Max(0, _seconds);

    protected override async Task OnInitializedAsync()
    {
        await LoadOptionsAsync();

        await LoadJobsAsync();

        _isLoading = false;
    }

    private async Task LoadOptionsAsync()
    {
        try
        {
            _options = await ApiClient.GetFromJsonAsync<VideoOptionsDto>("api/video-generation/options");

            if (_options is not null)
            {
                _seconds = _options.Durations.Contains(_seconds) ? _seconds : _options.Durations.FirstOrDefault();
                _size = _options.Sizes.Contains(_size) ? _size : _options.Sizes.FirstOrDefault() ?? string.Empty;
                if (_options.UsesProviderDefaults)
                    OnModeChanged(ModeNone);
            }
        }
        catch (HttpRequestException ex)
        {
            _optionsError = ex.StatusCode == System.Net.HttpStatusCode.BadRequest
                ? "مدل تولید ویدئو تنظیم نشده است؛ یک مدل از نوع «تولید ویدئو» بسازید و آن را در صفحه‌ی مدل‌های هوش مصنوعی به قابلیت «تولید ویدئو» اختصاص دهید."
                : ApiErrorMessage.Extract(ex.StatusCode is { } code ? (int)code : 500, null);
        }
    }

    private async Task LoadJobsAsync()
    {
        try
        {
            _jobs = await ApiClient.GetFromJsonAsync<List<VideoJobDto>>("api/video-generation") ?? new List<VideoJobDto>();
        }
        catch (HttpRequestException ex)
        {
            Notification.Show(ApiErrorMessage.Extract(ex.StatusCode is { } code ? (int)code : 500, null), "error");
        }

        SyncTimer();
    }

    private void OnModeChanged(string key)
    {
        _mode = key;
        _imageFile = null;
        _videoFile = null;
        _sourceJobId = null;
    }

    private void OnImageSelected(InputFileChangeEventArgs args) => _imageFile = args.File;

    private void OnVideoSelected(InputFileChangeEventArgs args) => _videoFile = args.File;

    private async Task SubmitAsync()
    {
        if (_options is null)
            return;

        var hasImage = _mode == ModeImage && _imageFile is not null;
        var hasVideo = _mode == ModeVideo && _videoFile is not null;
        var isRemix = _mode == ModeRemix && _sourceJobId is not null;

        // The same rules the API applies, so the admin hears about a problem before anything is uploaded.
        var invalid = VideoGenerationRules.ValidateRequest(new VideoRequestFacts(
            _prompt, _seconds, _size, hasImage, hasVideo, isRemix,
            _options.SupportsImageInput, _options.SupportsVideoInput,
            _options.Durations, _options.Sizes, _options.UsesProviderDefaults));

        if (invalid is null && _mode == ModeImage && !hasImage)
            invalid = "تصویر مرجع را انتخاب کنید یا «بدون ورودی مرجع» را برگزینید.";

        if (invalid is null && _mode == ModeVideo && !hasVideo)
            invalid = "ویدئوی مرجع را انتخاب کنید یا «بدون ورودی مرجع» را برگزینید.";

        if (invalid is null && _mode == ModeRemix && !isRemix)
            invalid = "ویدئویی را برای ساخت مجدد انتخاب کنید.";

        if (invalid is not null)
        {
            Notification.Show(invalid, "warning");
            return;
        }

        _isSending = true;

        try
        {
            using var content = new MultipartFormDataContent
            {
                { new StringContent(_prompt.Trim()), "prompt" },
                { new StringContent(_seconds.ToString(CultureInfo.InvariantCulture)), "seconds" },
                { new StringContent(_size), "size" },
                { new StringContent(Guid.NewGuid().ToString()), "requestId" }
            };

            if (isRemix)
                content.Add(new StringContent(_sourceJobId!.Value.ToString()), "sourceJobId");

            Stream? stream = null;

            if (hasImage)
            {
                stream = _imageFile!.OpenReadStream(_options.MaxImageBytes);
                content.Add(FilePart(stream, _imageFile.ContentType), "image", _imageFile.Name);
            }
            else if (hasVideo)
            {
                stream = _videoFile!.OpenReadStream(_options.MaxVideoBytes);
                content.Add(FilePart(stream, _videoFile.ContentType), "video", _videoFile.Name);
            }

            try
            {
                var response = await ApiClient.PostMultipartAsync("api/video-generation", content);

                if (!response.IsSuccessStatusCode)
                {
                    Notification.Show(
                        ApiErrorMessage.Extract((int)response.StatusCode, await response.Content.ReadAsStringAsync()),
                        "error");
                    return;
                }
            }
            finally
            {
                stream?.Dispose();
            }

            Notification.Show("درخواست ثبت شد؛ ساخت ویدئو چند دقیقه طول می‌کشد و پیشرفت آن در فهرست زیر دیده می‌شود.", "success");

            _prompt = string.Empty;
            OnModeChanged(ModeNone);

            await LoadJobsAsync();
        }
        catch (IOException)
        {
            Notification.Show("خواندن فایل انتخاب‌شده ممکن نبود یا حجم آن بیش از حد مجاز است.", "error");
        }
        catch (HttpRequestException)
        {
            Notification.Show("ارتباط با سرویس برقرار نشد؛ دوباره تلاش کنید.", "error");
        }
        finally
        {
            _isSending = false;
        }
    }

    private static StreamContent FilePart(Stream stream, string contentType)
    {
        var part = new StreamContent(stream);

        if (!string.IsNullOrWhiteSpace(contentType))
            part.Headers.ContentType = new MediaTypeHeaderValue(contentType);

        return part;
    }

    // ---------- polling ----------

    /// <summary>Checks the jobs every few seconds while any is unfinished, and stops when none is.</summary>
    private void SyncTimer()
    {
        var active = _jobs.Any(j => j.Status is VideoJobStatus.Queued or VideoJobStatus.InProgress);

        if (active && _timer is null && !_disposed)
        {
            _timer = new Timer(_ => _ = InvokeAsync(PollAsync), null, PollEvery, PollEvery);
        }
        else if (!active && _timer is not null)
        {
            _timer.Dispose();
            _timer = null;
        }
    }

    private async Task PollAsync()
    {
        if (_disposed)
            return;

        var before = _jobs.Where(j => j.Status is VideoJobStatus.Queued or VideoJobStatus.InProgress)
            .Select(j => j.Id)
            .ToHashSet();

        await LoadJobsAsync();

        foreach (var job in _jobs.Where(j => before.Contains(j.Id)))
        {
            if (job.Status == VideoJobStatus.Completed)
            {
                Notification.Show("ویدئوی شما آماده شد.", "success");

                if (_playingId is null)
                    await PlayAsync(job);
            }
            else if (job.Status == VideoJobStatus.Failed)
            {
                Notification.Show(job.Error ?? "ساخت ویدئو ناموفق بود.", "error");
            }
        }

        StateHasChanged();
    }

    // ---------- play / download / delete ----------

    private async Task PlayAsync(VideoJobDto job)
    {
        _isBusy = true;

        try
        {
            using var response = await ApiClient.GetAsync($"api/video-generation/{job.Id}/content?download=false");

            if (!response.IsSuccessStatusCode)
            {
                Notification.Show(
                    ApiErrorMessage.Extract((int)response.StatusCode, await response.Content.ReadAsStringAsync()),
                    "error");
                return;
            }

            var contentType = response.Content.Headers.ContentType?.MediaType ?? "video/mp4";

            await using var stream = await response.Content.ReadAsStreamAsync();
            using var reference = new DotNetStreamReference(stream, leaveOpen: true);

            await Js.InvokeVoidAsync("siloUi.playVideo", PlayerId, reference, contentType);

            _playingId = job.Id;
        }
        catch (HttpRequestException)
        {
            Notification.Show("ارتباط با سرویس برقرار نشد؛ دوباره تلاش کنید.", "error");
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task DownloadAsync(VideoJobDto job)
    {
        _isBusy = true;

        try
        {
            using var response = await ApiClient.GetAsync($"api/video-generation/{job.Id}/content");

            if (!response.IsSuccessStatusCode)
            {
                Notification.Show(
                    ApiErrorMessage.Extract((int)response.StatusCode, await response.Content.ReadAsStringAsync()),
                    "error");
                return;
            }

            var contentType = response.Content.Headers.ContentType?.MediaType ?? "video/mp4";

            var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                           ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                           ?? VideoGenerationRules.DownloadName(job.Id, job.CreatedAt, contentType);

            await using var stream = await response.Content.ReadAsStreamAsync();
            using var reference = new DotNetStreamReference(stream, leaveOpen: true);

            await Js.InvokeVoidAsync("siloUi.downloadFile", fileName, reference, contentType);
        }
        catch (HttpRequestException)
        {
            Notification.Show("ارتباط با سرویس برقرار نشد؛ دوباره تلاش کنید.", "error");
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task DeleteAsync(VideoJobDto job)
    {
        var confirmed = await Dialog.ConfirmAsync(
            "آیا از حذف این ویدئو اطمینان دارید؟ فایل آن نیز پاک می‌شود.",
            "توجه",
            "حذف",
            "انصراف");

        if (!confirmed)
            return;

        _isBusy = true;

        try
        {
            var response = await ApiClient.DeleteAsync($"api/video-generation/{job.Id}");

            if (!response.IsSuccessStatusCode)
            {
                Notification.Show(
                    ApiErrorMessage.Extract((int)response.StatusCode, await response.Content.ReadAsStringAsync()),
                    "error");
            }
            else
            {
                Notification.Show("ویدئو حذف شد.", "success");

                if (_playingId == job.Id)
                {
                    _playingId = null;
                    await Js.InvokeVoidAsync("siloUi.clearVideo", PlayerId);
                }
            }

            await LoadJobsAsync();
        }
        catch (HttpRequestException)
        {
            Notification.Show("ارتباط با سرویس برقرار نشد؛ دوباره تلاش کنید.", "error");
        }
        finally
        {
            _isBusy = false;
        }
    }

    // ---------- helpers ----------

    private static string Shorten(string text, int length)
        => text.Length <= length ? text : text[..length] + "…";

    private static string FormatMegabytes(long bytes) => (bytes / (1024d * 1024d)).ToString("0.#", CultureInfo.InvariantCulture);

    public void Dispose()
    {
        _disposed = true;
        _timer?.Dispose();
        _timer = null;
    }
}
