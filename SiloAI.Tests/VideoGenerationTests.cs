using Microsoft.Extensions.Options;
using SiloAI.Agent.Rag;
using SiloAI.Agent.VideoGeneration;
using SiloAI.Application.Api.Services;
using SiloAI.Application.Shared.Features;
using SiloAI.Domains;
using System.Net;
using System.Text;
using Xunit;

namespace SiloAI.Tests;

/// <summary>
/// Video generation: a text prompt (+ optional reference image / source video / remix) in, a video out.
/// A request is a job that a background worker sends to the provider, polls, stores and bills. The rules,
/// the provider client and the file store are tested here without a database; the migration, the model
/// page and the new page are guarded by source-contract tests.
/// </summary>
public class VideoGenerationTests
{
    private static readonly int[] Durations = [4, 8, 12];
    private static readonly string[] Sizes = ["1280x720", "720x1280"];

    private static VideoRequestFacts Facts(
        string? prompt = "a calm sea", int seconds = 8, string? size = "1280x720",
        bool image = false, bool video = false, bool remix = false,
        bool imageInput = true, bool videoInput = true)
        => new(prompt, seconds, size, image, video, remix, imageInput, videoInput, Durations, Sizes);

    // ---------- what a model entry offers ----------

    [Fact]
    public void A_model_without_options_offers_the_standard_lists()
    {
        Assert.Equal(VideoGenerationRules.DefaultDurations, VideoGenerationRules.ParseDurations(null));
        Assert.Equal(VideoGenerationRules.DefaultDurations, VideoGenerationRules.ParseDurations("  "));
        Assert.Equal(VideoGenerationRules.DefaultSizes, VideoGenerationRules.ParseSizes(null));
        Assert.Equal(VideoGenerationRules.DefaultSizes, VideoGenerationRules.ParseSizes("nonsense"));
    }

    [Fact]
    public void Durations_are_parsed_sorted_and_deduplicated()
        => Assert.Equal(new[] { 4, 8, 12 }, VideoGenerationRules.ParseDurations("12, 4;8 8,x,-1,0,999"));

    [Fact]
    public void Sizes_are_parsed_lowercased_and_deduplicated()
        => Assert.Equal(new[] { "1280x720", "720x1280" }, VideoGenerationRules.ParseSizes("1280X720, 720x1280 1280x720 bad"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("4,8,12")]
    [InlineData("5")]
    public void Valid_or_empty_durations_have_no_error(string? raw)
        => Assert.Null(VideoGenerationRules.ValidateDurations(raw));

    [Theory]
    [InlineData("4,abc")]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("301")]
    public void Invalid_durations_are_refused(string raw)
        => Assert.NotNull(VideoGenerationRules.ValidateDurations(raw));

    [Theory]
    [InlineData(null)]
    [InlineData("1280x720,720x1280")]
    public void Valid_or_empty_sizes_have_no_error(string? raw)
        => Assert.Null(VideoGenerationRules.ValidateSizes(raw));

    [Theory]
    [InlineData("1280")]
    [InlineData("1280*720")]
    [InlineData("1280x720,wide")]
    public void Invalid_sizes_are_refused(string raw)
        => Assert.NotNull(VideoGenerationRules.ValidateSizes(raw));

    [Fact]
    public void Options_are_stored_in_their_canonical_form_or_not_at_all()
    {
        Assert.Equal("4,8,12", VideoGenerationRules.NormalizeDurations(" 12 ,4, 8"));
        Assert.Equal("1280x720", VideoGenerationRules.NormalizeSizes("1280X720"));
        Assert.Null(VideoGenerationRules.NormalizeDurations(null));
        Assert.Null(VideoGenerationRules.NormalizeSizes(" "));
    }

    // ---------- a submit request ----------

    [Fact]
    public void A_plain_prompt_inside_the_models_options_is_accepted()
        => Assert.Null(VideoGenerationRules.ValidateRequest(Facts()));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void The_prompt_is_required(string? prompt)
        => Assert.NotNull(VideoGenerationRules.ValidateRequest(Facts(prompt: prompt)));

    [Fact]
    public void The_prompt_has_a_length_limit()
    {
        Assert.Null(VideoGenerationRules.ValidateRequest(Facts(prompt: new string('a', VideoGenerationRules.MaxPromptLength))));
        Assert.NotNull(VideoGenerationRules.ValidateRequest(Facts(prompt: new string('a', VideoGenerationRules.MaxPromptLength + 1))));
    }

    [Fact]
    public void Only_the_durations_and_sizes_of_the_model_are_accepted()
    {
        Assert.NotNull(VideoGenerationRules.ValidateRequest(Facts(seconds: 10)));
        Assert.NotNull(VideoGenerationRules.ValidateRequest(Facts(size: "999x999")));
        Assert.NotNull(VideoGenerationRules.ValidateRequest(Facts(size: null)));
        Assert.Null(VideoGenerationRules.ValidateRequest(Facts(size: " 720X1280 ")));
    }

    [Fact]
    public void A_reference_image_needs_a_model_that_accepts_images()
    {
        Assert.Null(VideoGenerationRules.ValidateRequest(Facts(image: true)));
        Assert.NotNull(VideoGenerationRules.ValidateRequest(Facts(image: true, imageInput: false)));
    }

    [Fact]
    public void A_source_video_or_a_remix_needs_a_model_that_accepts_videos()
    {
        Assert.Null(VideoGenerationRules.ValidateRequest(Facts(video: true)));
        Assert.Null(VideoGenerationRules.ValidateRequest(Facts(remix: true)));
        Assert.NotNull(VideoGenerationRules.ValidateRequest(Facts(video: true, videoInput: false)));
        Assert.NotNull(VideoGenerationRules.ValidateRequest(Facts(remix: true, videoInput: false)));
    }

    [Fact]
    public void Only_one_reference_can_be_sent_with_the_prompt()
    {
        Assert.NotNull(VideoGenerationRules.ValidateRequest(Facts(image: true, video: true)));
        Assert.NotNull(VideoGenerationRules.ValidateRequest(Facts(image: true, remix: true)));
        Assert.NotNull(VideoGenerationRules.ValidateRequest(Facts(video: true, remix: true)));
    }

    [Fact]
    public void Only_a_video_model_can_serve_video_generation()
    {
        Assert.Null(VideoGenerationRules.ValidateModel(AiModelKind.VideoGeneration));
        Assert.NotNull(VideoGenerationRules.ValidateModel(AiModelKind.Normal));
        Assert.NotNull(VideoGenerationRules.ValidateModel(AiModelKind.ImageGeneration));
    }

    // ---------- the provider's progress ----------

    [Theory]
    [InlineData("completed", VideoJobStatus.Completed)]
    [InlineData("Succeeded", VideoJobStatus.Completed)]
    [InlineData("failed", VideoJobStatus.Failed)]
    [InlineData("cancelled", VideoJobStatus.Failed)]
    [InlineData("expired", VideoJobStatus.Failed)]
    [InlineData("queued", VideoJobStatus.InProgress)]
    [InlineData("in_progress", VideoJobStatus.InProgress)]
    [InlineData("something-new", VideoJobStatus.InProgress)]
    [InlineData(null, VideoJobStatus.InProgress)]
    public void Provider_status_words_map_to_job_statuses(string? word, VideoJobStatus expected)
        => Assert.Equal(expected, VideoGenerationRules.MapProviderStatus(word));

    [Theory]
    [InlineData(null, 0)]
    [InlineData(0.0, 0)]
    [InlineData(0.5, 50)]
    [InlineData(1.0, 100)]
    [InlineData(37.0, 37)]
    [InlineData(250.0, 100)]
    [InlineData(-4.0, 0)]
    public void Progress_is_a_clamped_percentage(double? reported, int expected)
        => Assert.Equal(expected, VideoGenerationRules.NormalizeProgress(reported));

    [Fact]
    public void The_billed_seconds_are_the_reported_ones_else_the_requested_ones()
    {
        Assert.Equal(7.5m, VideoGenerationRules.BilledSeconds(7.5m, 8));
        Assert.Equal(8m, VideoGenerationRules.BilledSeconds(null, 8));
        Assert.Equal(8m, VideoGenerationRules.BilledSeconds(0m, 8));
        Assert.Equal(0m, VideoGenerationRules.BilledSeconds(null, -1));
    }

    [Fact]
    public void A_job_unfinished_for_too_long_is_expired()
    {
        var created = new DateTime(2026, 12, 9, 10, 0, 0);

        Assert.False(VideoGenerationRules.IsExpired(created, created.AddMinutes(59)));
        Assert.True(VideoGenerationRules.IsExpired(created, created.AddMinutes(61)));
    }

    [Fact]
    public void A_job_is_given_up_after_repeated_failed_checks()
    {
        Assert.False(VideoGenerationRules.ShouldGiveUp(VideoGenerationRules.MaxPollFailures - 1));
        Assert.True(VideoGenerationRules.ShouldGiveUp(VideoGenerationRules.MaxPollFailures));
    }

    // ---------- who sees a job ----------

    [Fact]
    public void An_admin_sees_every_job_and_a_customer_only_its_own()
    {
        Assert.True(VideoGenerationRules.CanAccess(true, null, 5));
        Assert.True(VideoGenerationRules.CanAccess(true, null, null));
        Assert.True(VideoGenerationRules.CanAccess(false, 5, 5));
        Assert.False(VideoGenerationRules.CanAccess(false, 5, 6));
        Assert.False(VideoGenerationRules.CanAccess(false, 5, null));
        Assert.False(VideoGenerationRules.CanAccess(false, null, null));
    }

    // ---------- files ----------

    [Fact]
    public void Videos_are_recognised_by_their_bytes()
    {
        Assert.Equal("video/mp4", VideoGenerationRules.DetectVideoType([0, 0, 0, 0x18, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'m', (byte)'p', (byte)'4', (byte)'2']));
        Assert.Equal("video/quicktime", VideoGenerationRules.DetectVideoType([0, 0, 0, 0x14, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'q', (byte)'t', (byte)' ', (byte)' ']));
        Assert.Equal("video/webm", VideoGenerationRules.DetectVideoType([0x1A, 0x45, 0xDF, 0xA3, 0x01]));
        Assert.Null(VideoGenerationRules.DetectVideoType("<html>not a video</html>"u8));
        Assert.Null(VideoGenerationRules.DetectVideoType([]));
    }

    [Fact]
    public void Download_names_carry_the_date_the_job_id_and_the_right_extension()
    {
        var id = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");
        var created = new DateTime(2026, 12, 9, 13, 5, 7);

        Assert.Equal("video-20261209-130507-0f8fad5b.mp4", VideoGenerationRules.DownloadName(id, created, "video/mp4"));
        Assert.EndsWith(".webm", VideoGenerationRules.DownloadName(id, created, "video/webm"));
        Assert.EndsWith(".mov", VideoGenerationRules.DownloadName(id, created, "video/quicktime"));
    }

    [Fact]
    public void The_disk_store_keeps_files_and_refuses_paths()
    {
        var root = Path.Combine(Path.GetTempPath(), "silo-video-tests-" + Guid.NewGuid().ToString("N"));

        try
        {
            var store = new DiskVideoFileStore(Options.Create(new VideoGenerationOptions { StoragePath = root }));

            store.SaveAsync("a.mp4", [1, 2, 3], default).GetAwaiter().GetResult();

            Assert.Equal(3, store.SizeOf("a.mp4"));
            Assert.Equal(new byte[] { 1, 2, 3 }, store.ReadAsync("a.mp4", default).GetAwaiter().GetResult());

            using (var read = store.OpenRead("a.mp4"))
            {
                Assert.NotNull(read);
            }

            Assert.Null(store.OpenRead("missing.mp4"));
            Assert.Null(store.SizeOf("missing.mp4"));

            store.Delete("a.mp4");
            store.Delete("a.mp4");
            store.Delete(null);

            Assert.Null(store.SizeOf("a.mp4"));

            Assert.Throws<ArgumentException>(() => store.SizeOf("../escape.mp4"));
            Assert.Throws<ArgumentException>(() => store.OpenRead("sub/file.mp4"));
            Assert.Throws<ArgumentException>(() => store.OpenRead(" "));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    // ---------- the provider client ----------

    private sealed class RecordingHandler(HttpStatusCode status, string body, byte[]? bytes = null) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastRequest = request;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);

            return new HttpResponseMessage(status)
            {
                Content = bytes is null
                    ? new StringContent(body, Encoding.UTF8, "application/json")
                    : new ByteArrayContent(bytes)
            };
        }
    }

    private static HttpVideoBackend Backend(RecordingHandler handler) => new(
        Options.Create(new OpenAIOptions { ApiKey = "secret", Endpoint = "https://gw.example/api/v1/" }),
        new HttpClient(handler));

    [Fact]
    public async Task Create_posts_a_multipart_form_to_videos_with_the_bearer_key()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK, """{"id":"video_1","status":"queued","progress":0,"seconds":"8"}""");

        var job = await Backend(handler).CreateAsync("openai/sora-2", "a calm sea", 8, "1280x720", null, default);

        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Equal("https://gw.example/api/v1/videos", handler.LastRequest.RequestUri!.ToString());
        Assert.Equal("Bearer", handler.LastRequest.Headers.Authorization!.Scheme);
        Assert.Equal("secret", handler.LastRequest.Headers.Authorization.Parameter);
        Assert.Contains("name=model", handler.LastBody);
        Assert.Contains("openai/sora-2", handler.LastBody);
        Assert.Contains("a calm sea", handler.LastBody);
        Assert.Contains("name=seconds", handler.LastBody);
        Assert.Contains("name=size", handler.LastBody);
        Assert.DoesNotContain("input_reference", handler.LastBody);
        Assert.Equal("video_1", job.Id);
        Assert.Equal(8m, job.Seconds);
    }

    [Fact]
    public async Task Create_sends_the_reference_file_as_input_reference()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK, """{"id":"video_2","status":"queued"}""");
        var png = new VideoInputFile([0x89, 0x50, 0x4E, 0x47], "image/png", "start.png");

        await Backend(handler).CreateAsync("m", "p", 4, "720x1280", png, default);

        Assert.Contains("name=input_reference", handler.LastBody);
        Assert.Contains("start.png", handler.LastBody);
        Assert.Contains("image/png", handler.LastBody);
    }

    [Fact]
    public async Task Remix_posts_the_prompt_to_the_source_videos_remix_endpoint()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK, """{"id":"video_3","status":"queued"}""");

        var job = await Backend(handler).RemixAsync("video_1", "make it night", default);

        Assert.Equal("https://gw.example/api/v1/videos/video_1/remix", handler.LastRequest!.RequestUri!.ToString());
        Assert.Contains("make it night", handler.LastBody);
        Assert.Equal("video_3", job.Id);
    }

    [Fact]
    public async Task Get_reads_the_status_progress_and_error_of_a_job()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK,
            """{"id":"video_1","status":"failed","progress":40,"error":{"message":"content policy"}}""");

        var job = await Backend(handler).GetAsync("video_1", default);

        Assert.Equal(HttpMethod.Get, handler.LastRequest!.Method);
        Assert.Equal("https://gw.example/api/v1/videos/video_1", handler.LastRequest.RequestUri!.ToString());
        Assert.Equal("failed", job.Status);
        Assert.Equal(40d, job.Progress);
        Assert.Equal("content policy", job.Error);
    }

    [Fact]
    public async Task Download_streams_the_content_endpoint_into_the_destination()
    {
        var bytes = new byte[] { 0, 0, 0, 0x18, (byte)'f', (byte)'t', (byte)'y', (byte)'p', 1, 2, 3 };
        var handler = new RecordingHandler(HttpStatusCode.OK, "", bytes);
        using var destination = new MemoryStream();

        await Backend(handler).DownloadAsync("video_1", destination, default);

        Assert.Equal("https://gw.example/api/v1/videos/video_1/content", handler.LastRequest!.RequestUri!.ToString());
        Assert.Equal(bytes, destination.ToArray());
    }

    [Fact]
    public async Task Provider_errors_become_readable_exceptions()
    {
        var failing = new RecordingHandler(HttpStatusCode.BadRequest, """{"error":{"message":"bad size"}}""");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Backend(failing).CreateAsync("m", "p", 4, "1x1", null, default));
        Assert.Contains("400", ex.Message);
        Assert.Contains("bad size", ex.Message);

        var download = new RecordingHandler(HttpStatusCode.NotFound, """{"error":"gone"}""");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Backend(download).DownloadAsync("v", new MemoryStream(), default));
    }

    [Fact]
    public async Task A_missing_key_or_endpoint_fails_before_any_call()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK, "{}");
        var backend = new HttpVideoBackend(Options.Create(new OpenAIOptions()), new HttpClient(handler));

        await Assert.ThrowsAsync<InvalidOperationException>(() => backend.GetAsync("v", default));
        Assert.Null(handler.LastRequest);
    }

    [Fact]
    public void Job_json_is_parsed_with_numbers_or_numeric_strings()
    {
        var a = HttpVideoBackend.ParseJob("""{"id":"x","status":"in_progress","progress":55.5,"seconds":12}""");
        var b = HttpVideoBackend.ParseJob("""{"id":"y","status":"completed","progress":"100","seconds":"8","error":"none"}""");

        Assert.Equal(55.5, a.Progress);
        Assert.Equal(12m, a.Seconds);
        Assert.Equal(100d, b.Progress);
        Assert.Equal(8m, b.Seconds);
        Assert.Equal("none", b.Error);
    }

    [Fact]
    public void A_response_without_a_job_id_is_refused()
        => Assert.Throws<InvalidOperationException>(() => HttpVideoBackend.ParseJob("""{"status":"queued"}"""));

    // ---------- model ----------

    [Fact]
    public void The_new_enum_members_are_appended_without_renumbering()
    {
        Assert.Equal(6, (int)AiModelKind.VideoGeneration);
        Assert.Equal(10, (int)UsageFeature.VideoGeneration);
        Assert.Equal(1, (int)VideoJobStatus.Queued);
        Assert.Equal(2, (int)VideoJobStatus.InProgress);
        Assert.Equal(3, (int)VideoJobStatus.Completed);
        Assert.Equal(4, (int)VideoJobStatus.Failed);
    }

    [Fact]
    public void New_video_fields_default_to_neutral_values()
    {
        var model = new AiModel();
        var job = new VideoGenerationJob();

        Assert.False(model.SupportsVideoInput);
        Assert.False(model.SupportsVideoOutput);
        Assert.Equal(0m, model.PricePerVideoSecondUsd);
        Assert.Null(model.VideoDurations);
        Assert.Null(model.VideoSizes);
        Assert.Equal(0m, new UsageRecord().VideoSeconds);
        Assert.Null(job.CustomerId);
        Assert.Null(job.ChargeToman);
        Assert.Equal(0, job.PollFailures);
    }

    [Fact]
    public void Video_generation_has_a_display_name_as_a_feature_and_as_a_model_kind()
    {
        Assert.False(string.IsNullOrWhiteSpace(UsageFeature.VideoGeneration.ToDisplay()));
        Assert.False(string.IsNullOrWhiteSpace(AiModelKind.VideoGeneration.ToDisplay()));
    }

    // ---------- source contracts: migration, snapshot, API, pages ----------

    private static string? RepoFile(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);

        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SiloAI.slnx")))
            dir = dir.Parent;

        return dir is null ? null : Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray());
    }

    private static string? Read(params string[] parts)
    {
        var path = RepoFile(parts);

        return path is null ? null : File.ReadAllText(path);
    }

    [Fact]
    public void The_video_migration_exists_with_its_designer_and_matches_the_snapshot()
    {
        var migrations = RepoFile("SiloAI.Domains", "Migrations");

        if (migrations is null) return;

        var migration = File.ReadAllText(Path.Combine(migrations, "20261209120000_AddVideoGeneration.cs"));
        var designer = File.ReadAllText(Path.Combine(migrations, "20261209120000_AddVideoGeneration.Designer.cs"));
        var snapshot = File.ReadAllText(Path.Combine(migrations, "AiApiContextModelSnapshot.cs"));

        Assert.Contains("[Migration(\"20261209120000_AddVideoGeneration\")]", designer);

        var marker = "#pragma warning disable 612, 618";

        Assert.Equal(
            snapshot[snapshot.IndexOf(marker, StringComparison.Ordinal)..],
            designer[designer.IndexOf(marker, StringComparison.Ordinal)..]);

        foreach (var column in new[]
        {
            "fld_PricePerVideoSecondUsd", "fld_SupportsVideoInput", "fld_SupportsVideoOutput",
            "fld_VideoDurations", "fld_VideoSizes", "fld_VideoSeconds", "tbl_VideoGenerationJobs"
        })
        {
            Assert.Contains(column, migration);
            Assert.Contains(column, snapshot);
        }

        Assert.Contains("protected override void Down", migration);
        Assert.Contains("DropTable", migration);
    }

    [Fact]
    public void The_video_api_accepts_jwt_and_api_keys_and_supports_range_playback()
    {
        var controller = Read("SiloAI.Api", "Controllers", "VideoGenerationController.cs");

        if (controller is null) return;

        Assert.Contains("[Route(\"api/video-generation\")]", controller);
        Assert.Contains("JwtBearerDefaults.AuthenticationScheme", controller);
        Assert.Contains("ApiKeyAuthenticationHandler.SchemeName", controller);
        Assert.Contains("enableRangeProcessing: true", controller);
        Assert.Contains("[HttpGet(\"{id:guid}/content\")]", controller);
        Assert.Contains("Accepted(", controller);
    }

    [Fact]
    public void The_video_services_are_registered_and_the_worker_runs_in_the_background()
    {
        var services = Read("SiloAI.Application.Api", "ApplicationAiApiServices.cs");
        var program = Read("SiloAI.Api", "Program.Services.cs");

        if (services is null || program is null) return;

        Assert.Contains("AddHostedService<VideoGenerationWorker>", services);
        Assert.Contains("IVideoFileStore", services);
        Assert.Contains("IVideoJobProcessor", services);
        Assert.Contains("IVideoBackend", program);
    }

    [Fact]
    public void The_video_page_is_admin_only_uses_telerik_and_is_linked_for_admins()
    {
        var page = Read("SiloAI.UI", "Pages", "VideoGeneration.razor");
        var layout = Read("SiloAI.UI", "Shared", "MainLayout.razor");

        if (page is null || layout is null) return;

        Assert.Contains("@page \"/video-generation\"", page);
        Assert.Contains("@attribute [Authorize(Policy = UiPolicies.AdminOnly)]", page);
        Assert.Contains("<TelerikGrid", page);
        Assert.Contains("<TelerikTextArea", page);
        Assert.Contains("<TelerikDropDownList", page);
        Assert.Contains("<video", page);

        var link = layout.IndexOf("href=\"/video-generation\"", StringComparison.Ordinal);
        Assert.True(link > 0, "The sidebar must link to /video-generation.");

        var open = layout.LastIndexOf("<AuthorizeView", link, StringComparison.Ordinal);
        var close = layout.LastIndexOf("</AuthorizeView>", link, StringComparison.Ordinal);

        Assert.True(open > close, "The link must sit inside an AuthorizeView that is still open.");
        Assert.Contains("UiPolicies.AdminOnly", layout.Substring(open, link - open));
    }

    [Fact]
    public void The_models_page_can_define_video_models()
    {
        var page = Read("SiloAI.UI", "Pages", "AiModels.razor");
        var code = Read("SiloAI.UI", "Pages", "AiModels.razor.cs");

        if (page is null || code is null) return;

        Assert.Contains("AiModelKind.VideoGeneration", page);
        Assert.Contains("_form.SupportsVideoInput", page);
        Assert.Contains("_form.VideoDurations", page);
        Assert.Contains("_form.VideoSizes", page);
        Assert.Contains("_form.PricePerVideoSecondUsd", page);
        Assert.Contains("AiModelKind.VideoGeneration", code);
    }

    [Fact]
    public void The_player_helpers_exist_for_the_page()
    {
        var js = Read("SiloAI.UI", "wwwroot", "js", "silo-ui.js");

        if (js is null) return;

        Assert.Contains("playVideo", js);
        Assert.Contains("downloadFile", js);
        Assert.Contains("clearVideo", js);
    }
}
