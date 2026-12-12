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

/// <summary>
/// The provider side of video generation. Rendering is asynchronous at the provider too: create (or
/// remix) returns a job id; the job is polled; the finished video is downloaded.
/// </summary>
public interface IVideoBackend
{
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
/// backend): <c>POST videos</c> (multipart: model, prompt, seconds, size, input_reference),
/// <c>POST videos/{id}/remix</c>, <c>GET videos/{id}</c> and <c>GET videos/{id}/content</c>.
/// </summary>
public sealed class HttpVideoBackend(IOptions<OpenAIOptions> options, HttpClient? http = null) : IVideoBackend
{
    // Downloads of a finished video can be large; the call has no fixed short timeout.
    private static readonly HttpClient SharedHttp = new() { Timeout = TimeSpan.FromMinutes(15) };

    private readonly HttpClient _http = http ?? SharedHttp;

    public async Task<VideoBackendJob> CreateAsync(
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

    public async Task<VideoBackendJob> RemixAsync(
        string sourceProviderVideoId, string prompt, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Post, $"videos/{Uri.EscapeDataString(sourceProviderVideoId)}/remix");
        request.Content = new StringContent(new JsonObject { ["prompt"] = prompt }.ToJsonString(), Encoding.UTF8, "application/json");

        return ParseJob(await SendAsync(request, cancellationToken));
    }

    public async Task<VideoBackendJob> GetAsync(string providerVideoId, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, $"videos/{Uri.EscapeDataString(providerVideoId)}");

        return ParseJob(await SendAsync(request, cancellationToken));
    }

    public async Task DownloadAsync(string providerVideoId, Stream destination, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, $"videos/{Uri.EscapeDataString(providerVideoId)}/content");
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException($"Video download failed ({(int)response.StatusCode}): {Truncate(body, 300)}");
        }

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        await source.CopyToAsync(destination, cancellationToken);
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
            throw new InvalidOperationException(
                $"Video model call failed ({(int)response.StatusCode}): {Truncate(json, 500)}");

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
