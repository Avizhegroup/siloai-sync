using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using System.Net.Http.Headers;

namespace SiloAI.UI.Services;

/// <summary>
/// Scoped HTTP client for the AI API that automatically attaches the JWT bearer token.
/// </summary>
public class AiApiClient(IHttpClientFactory factory, ProtectedLocalStorage storage)
{
    /// <summary>
    /// The customer the admin works on behalf of (chosen with the data-scope picker). When set, every
    /// call carries it in the X-Customer-Id header, so documents, instructions and chat act on that
    /// customer's data; null = no customer chosen (the admin sees everything, as before).
    /// </summary>
    public int? CustomerId { get; set; }

    /// <summary>
    /// Optional, only together with <see cref="CustomerId"/>: the platform's own id of one end user
    /// of that customer (X-Related-Account-Id), to work on that user's private data.
    /// </summary>
    public string? RelatedAccountId { get; set; }

    private async Task<HttpClient> GetHttpClientAsync()
    {
        var client = factory.CreateClient("AiApi");

        try
        {
            var tokenResult = await storage.GetAsync<string>("jwt");

            if (tokenResult.Success && !string.IsNullOrWhiteSpace(tokenResult.Value))
            {
                client.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", tokenResult.Value);
            }
        }
        catch
        {
        }

        if (CustomerId is { } customerId)
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation(RelatedAccountHeaders.CustomerId, customerId.ToString());

            if (!string.IsNullOrWhiteSpace(RelatedAccountId))
                client.DefaultRequestHeaders.TryAddWithoutValidation(RelatedAccountHeaders.RelatedAccountId, RelatedAccountId.Trim());
        }

        return client;
    }

    public async Task<T?> GetFromJsonAsync<T>(string requestUri)
    {
        var client = await GetHttpClientAsync();

        return await client.GetFromJsonAsync<T>(requestUri);
    }

    public async Task<HttpResponseMessage> PostAsJsonAsync<T>(string requestUri, T value)
    {
        var client = await GetHttpClientAsync();

        return await client.PostAsJsonAsync(requestUri, value);
    }

    /// <summary>
    /// A raw GET (headers first, body streamed): for downloads such as a finished video, whose body
    /// must not be buffered or parsed as JSON.
    /// </summary>
    public async Task<HttpResponseMessage> GetAsync(string requestUri)
    {
        var client = await GetHttpClientAsync();

        return await client.GetAsync(requestUri, HttpCompletionOption.ResponseHeadersRead);
    }

    public async Task<HttpResponseMessage> DeleteAsync(string requestUri)
    {
        var client = await GetHttpClientAsync();

        return await client.DeleteAsync(requestUri);
    }

    public async Task<HttpResponseMessage> PutAsJsonAsync<T>(string requestUri, T value)
    {
        var client = await GetHttpClientAsync();
        return await client.PutAsJsonAsync(requestUri, value);
    }

    public async Task<HttpResponseMessage> PostMultipartAsync(string requestUri, MultipartFormDataContent content)
    {
        var client = await GetHttpClientAsync();
        return await client.PostAsync(requestUri, content);
    }
}
