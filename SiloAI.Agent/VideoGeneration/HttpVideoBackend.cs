using Microsoft.Extensions.Options;
using SiloAI.Agent.Rag;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace SiloAI.Agent.VideoGeneration;

/// <summary>The provider's view of one video job.</summary>
/// <param name="Id">The provider's id of the video.</param>
/// <param name="Status">The provider's status word (mapped by <c>VideoGenerationRules.MapProviderStatus</c>).</param>
/// <param name="Progress">0–100 or a 0–1 fraction, when reported.</param>
/// <param name="Seconds">Seconds of video the provider says it produced/will produce, when reported.</param>
/// <param name="Error">The provider's error message for a failed job.</param>
public sealed record VideoBackendJob(string Id, string Status, double? Progress, decimal? Seconds, string? Error);

/// <summary>An input file (reference image or source video) sent with a video request.</summary>
public sealed record VideoInputFile(byte[] Data, string ContentType, string FileName);

/// <summary>How the create request is encoded (section <c>VideoGeneration</c> of appsettings).</summary>
public class VideoBackendOptions
{
    /// <summary>"Json" (default; what gateways parse) or "Multipart" (the OpenAI multipart form).</summary>
    public string RequestFormat { get; set; } = "Json";

    /// <summary>Send <c>seconds</c> as a JSON number instead of the OpenAI string (e.g. "8").</summary>
    public bool SecondsAsNumber { get; set; }

    /// <summary>
    /// How a reference image is written in a JSON request: "ImageUrlObject" (default,
    /// <c>"input_reference": { "image_url": "data:..." }</c>) or "String" (<c>"input_reference": "data:..."</c>).
    /// </summary>
    public string ReferenceImageStyle { get; set; } = "ImageUrlObject";

    public bool IsMultipart => string.Equals(RequestFormat, "Multipart", StringComparison.OrdinalIgnoreCase);

    public bool IsLiara => string.Equals(RequestFormat, "Liara", StringComparison.OrdinalIgnoreCase);

    public bool ReferenceAsString => string.Equals(ReferenceImageStyle, "String", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// The provider side of video generation. Rendering is asynchronous at the provider too: create (or
/// remix) returns a job id; the job is polled; the finished video is downloaded.
/// </summary>
public interface IVideoBackend
{
    /// <summary>
    /// True when the provider call can carry an uploaded source video (a multipart request). A JSON
    /// request can carry a reference image (as a data URL) and a remix, but not a video file.
    /// </summary>
    bool AcceptsUploadedVideo { get; }

    /// <summary>True when the provider only accepts a prompt and returns the finished video synchronously.</summary>
    bool UsesProviderDefaults { get; }

    /// <summary>Starts a video from a prompt (+ optional reference image or source video).</summary>
    Task<VideoBackendJob> CreateAsync(
        string model, string prompt, int seconds, string size, VideoInputFile? reference, CancellationToken cancellationToken);

    /// <summary>Starts a modified copy of a video the provider already holds.</summary>
    Task<VideoBackendJob> RemixAsync(
        string sourceProviderVideoId, string prompt, CancellationToken cancellationToken);

    Task<VideoBackendJob> GetAsync(string providerVideoId, CancellationToken cancellationToken);

    /// <summary>Streams the finished video's bytes into <paramref name="destination"/>.</summary>
    Task DownloadAsync(string providerVideoId, Stream destination, CancellationToken cancellationToken);
}

/// <summary>
/// Calls the gateway's OpenAI-style video endpoints directly (the same gateway and key as the image
/// backend): <c>POST videos</c> (a JSON body: model, prompt, seconds, size and optionally
/// input_reference; or, when configured, the multipart form), <c>POST videos/{id}/remix</c>,
/// <c>GET videos/{id}</c> and <c>GET videos/{id}/content</c>.
/// The gateway does not parse a multipart create request ("value must be of type object"), hence JSON
/// by default.
/// </summary>
public sealed class HttpVideoBackend(
    IOptions<OpenAIOptions> options,
    HttpClient? http = null,
    IOptions<VideoBackendOptions>? videoOptions = null) : IVideoBackend
{
    private readonly VideoBackendOptions _video = videoOptions?.Value ?? new VideoBackendOptions();

    public bool AcceptsUploadedVideo => _video.IsMultipart;

    public bool UsesProviderDefaults => _video.IsLiara;

    private const string LiaraPrefix = "liara:";
    private static readonly HttpClient SharedHttp = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromMinutes(15)
    };

    private readonly HttpClient _http = http ?? SharedHttp;

    public async Task<VideoBackendJob> CreateAsync(
        string model, string prompt, int seconds, string size, VideoInputFile? reference, CancellationToken cancellationToken)
    {
        if (_video.IsLiara)
        {
            if (reference is not null || seconds != 0 || !string.IsNullOrEmpty(size))
                throw new InvalidOperationException("Liara video generation accepts only a model and prompt; duration, size and reference inputs are not supported.");

            using var request = CreateRequest(HttpMethod.Post, "videos");
            request.Content = new StringContent(new JsonObject { ["model"] = model, ["prompt"] = prompt }.ToJsonString(), Encoding.UTF8, "application/json");
            var result = JsonNode.Parse(await SendAsync(request, cancellationToken));
            var path = result?["liara_video_url"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(path))
                throw new InvalidOperationException("Liara returned no video download URL.");

            var uri = ResolveLiaraUri(path);
            var id = LiaraPrefix + uri.PathAndQuery;
            if (id.Length > 200)
                throw new InvalidOperationException("Liara returned a video URL too long to store.");

            return new VideoBackendJob(id, "completed", 100, null, null);
        }

        if (_video.IsMultipart)
            return await CreateMultipartAsync(model, prompt, seconds, size, reference, cancellationToken);

        if (reference is not null && reference.ContentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "This video service takes the request as JSON, which cannot carry an uploaded video; use a reference image or remix an earlier video.");
        }

        try
        {
            return await CreateJsonAsync(model, prompt, seconds, size, reference, _video.SecondsAsNumber, cancellationToken);
        }
        catch (VideoProviderException ex) when (ex.StatusCode == 400 && MentionsSeconds(ex.Body))
        {
            // The gateway disagrees about the type of "seconds" (string vs number): try the other one once.
            return await CreateJsonAsync(model, prompt, seconds, size, reference, !_video.SecondsAsNumber, cancellationToken);
        }
    }

    private async Task<VideoBackendJob> CreateJsonAsync(
        string model, string prompt, int seconds, string size, VideoInputFile? reference, bool secondsAsNumber, CancellationToken cancellationToken)
    {
        var body = BuildCreateBody(model, prompt, seconds, size, reference, secondsAsNumber, _video.ReferenceAsString);

        using var request = CreateRequest(HttpMethod.Post, "videos");
        request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");

        return ParseJob(await SendAsync(request, cancellationToken));
    }

    /// <summary>The JSON body of a create request (public so the exact shape can be tested).</summary>
    public static JsonObject BuildCreateBody(
        string model, string prompt, int seconds, string size, VideoInputFile? reference, bool secondsAsNumber, bool referenceAsString)
    {
        var body = new JsonObject
        {
            ["model"] = model,
            ["prompt"] = prompt,
            ["seconds"] = secondsAsNumber
                ? JsonValue.Create(seconds)
                : JsonValue.Create(seconds.ToString(CultureInfo.InvariantCulture)),
            ["size"] = size
        };

        if (reference is not null)
        {
            var dataUrl = $"data:{reference.ContentType};base64,{Convert.ToBase64String(reference.Data)}";

            body["input_reference"] = referenceAsString
                ? JsonValue.Create(dataUrl)
                : new JsonObject { ["image_url"] = dataUrl };
        }

        return body;
    }

    private async Task<VideoBackendJob> CreateMultipartAsync(
        string model, string prompt, int seconds, string size, VideoInputFile? reference, CancellationToken cancellationToken)
    {
        using var form = new MultipartFormDataContent
        {
            { new StringContent(model), "model" },
            { new StringContent(prompt), "prompt" },
            { new StringContent(seconds.ToString(CultureInfo.InvariantCulture)), "seconds" },
            { new StringContent(size), "size" }
        };

        if (reference is not null)
        {
            var part = new ByteArrayContent(reference.Data);
            part.Headers.ContentType = new MediaTypeHeaderValue(reference.ContentType);
            form.Add(part, "input_reference", reference.FileName);
        }

        using var request = CreateRequest(HttpMethod.Post, "videos");
        request.Content = form;

        return ParseJob(await SendAsync(request, cancellationToken));
    }

    private static bool MentionsSeconds(string? body)
        => body is not null && body.Contains("seconds", StringComparison.OrdinalIgnoreCase);

    public async Task<VideoBackendJob> RemixAsync(
        string sourceProviderVideoId, string prompt, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Post, $"videos/{Uri.EscapeDataString(sourceProviderVideoId)}/remix");
        request.Content = new StringContent(new JsonObject { ["prompt"] = prompt }.ToJsonString(), Encoding.UTF8, "application/json");

        return ParseJob(await SendAsync(request, cancellationToken));
    }

    public async Task<VideoBackendJob> GetAsync(string providerVideoId, CancellationToken cancellationToken)
    {
        if (providerVideoId.StartsWith(LiaraPrefix, StringComparison.Ordinal))
        {
            ResolveLiaraUri(providerVideoId[LiaraPrefix.Length..]);
            return new VideoBackendJob(providerVideoId, "completed", 100, null, null);
        }

        using var request = CreateRequest(HttpMethod.Get, $"videos/{Uri.EscapeDataString(providerVideoId)}");

        return ParseJob(await SendAsync(request, cancellationToken));
    }

    public async Task DownloadAsync(string providerVideoId, Stream destination, CancellationToken cancellationToken)
    {
        using var request = providerVideoId.StartsWith(LiaraPrefix, StringComparison.Ordinal)
            ? CreateLiaraDownloadRequest(providerVideoId[LiaraPrefix.Length..])
            : CreateRequest(HttpMethod.Get, $"videos/{Uri.EscapeDataString(providerVideoId)}/content");
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException($"Video download failed ({(int)response.StatusCode}): {Truncate(body, 300)}");
        }

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        await source.CopyToAsync(destination, cancellationToken);
    }

    private Uri ResolveLiaraUri(string path)
    {
        var endpoint = new Uri(options.Value.Endpoint);
        var origin = new Uri(endpoint.GetLeftPart(UriPartial.Authority));
        if (!Uri.TryCreate(origin, path, out var uri) || uri.Scheme != origin.Scheme ||
            uri.Host != origin.Host || uri.Port != origin.Port || !string.IsNullOrEmpty(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Fragment))
            throw new InvalidOperationException("Liara returned an invalid or cross-origin video URL.");
        return uri;
    }

    private HttpRequestMessage CreateLiaraDownloadRequest(string path)
    {
        var request = CreateRequest(HttpMethod.Get, "videos");
        request.RequestUri = ResolveLiaraUri(path);
        return request;
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        var o = options.Value;

        if (string.IsNullOrWhiteSpace(o.ApiKey) || string.IsNullOrWhiteSpace(o.Endpoint))
            throw new InvalidOperationException("OpenAI:ApiKey and OpenAI:Endpoint must be configured.");

        var request = new HttpRequestMessage(method, o.Endpoint.TrimEnd('/') + "/" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.ApiKey);
        return request;
    }

    private async Task<string> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var response = await _http.SendAsync(request, cancellationToken);
        var json = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new VideoProviderException((int)response.StatusCode, json);

        return json;
    }

    /// <summary>Parses <c>{ "id", "status", "progress", "seconds", "error": { "message" } }</c>.</summary>
    public static VideoBackendJob ParseJob(string json)
    {
        var root = JsonNode.Parse(json) ?? throw new InvalidOperationException("Empty response from video model.");

        var id = root["id"]?.GetValue<string>();

        if (string.IsNullOrWhiteSpace(id))
            throw new InvalidOperationException("The video model returned no job id: " + Truncate(json, 300));

        return new VideoBackendJob(
            id,
            root["status"]?.GetValue<string>() ?? "queued",
            ReadDouble(root["progress"]),
            (decimal?)ReadDouble(root["seconds"]),
            ReadError(root["error"]));
    }

    // Providers send numbers as numbers or as strings ("8"); accept both.
    private static double? ReadDouble(JsonNode? node)
    {
        if (node is null)
            return null;

        try
        {
            var value = node.GetValueKind() switch
            {
                System.Text.Json.JsonValueKind.Number => node.GetValue<double>(),
                System.Text.Json.JsonValueKind.String when double.TryParse(
                    node.GetValue<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) => parsed,
                _ => (double?)null
            };

            return value;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static string? ReadError(JsonNode? node)
    {
        if (node is null)
            return null;

        return node.GetValueKind() switch
        {
            System.Text.Json.JsonValueKind.String => node.GetValue<string>(),
            System.Text.Json.JsonValueKind.Object => node["message"]?.GetValue<string>() ?? node.ToJsonString(),
            _ => null
        };
    }

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";
}

/// <summary>A failed provider call (keeps the status code and body so the caller can react).</summary>
public sealed class VideoProviderException(int statusCode, string body)
    : InvalidOperationException($"Video model call failed ({statusCode}): {Truncate(body)}")
{
    public int StatusCode { get; } = statusCode;

    public string Body { get; } = body;

    private static string Truncate(string s) => s.Length <= 500 ? s : s[..500] + "…";
}
