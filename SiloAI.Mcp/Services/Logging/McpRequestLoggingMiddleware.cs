using System.Text.Json;
using Microsoft.Extensions.Options;
using Serilog.Context;
using SiloAI.Mcp.Options;
using ISerilogDiagnosticContext = Serilog.IDiagnosticContext;

namespace SiloAI.Mcp.Services.Logging;

/// <summary>One JSON-RPC message found in an MCP request body.</summary>
public sealed record McpMessageInfo(
    string Method, string? Id, string? ToolName, IReadOnlyDictionary<string, string>? Arguments, string? ClientInfo);

/// <summary>
/// Logs what an MCP client actually asked for. The HTTP summary line (method, path, status, elapsed time,
/// client address, user agent) comes from Serilog request logging; this middleware adds the MCP level:
/// every JSON-RPC message of a request (<c>initialize</c>, <c>tools/list</c>, <c>tools/call</c> with tool
/// name and arguments, ...) and the caller's authentication method and key fingerprint — as one log event per
/// message, and as properties on the HTTP summary line and on every log event written while the request is
/// handled. Secrets are never logged (see <see cref="McpLoggingOptions"/>).
/// </summary>
public sealed class McpRequestLoggingMiddleware(
    RequestDelegate next,
    McpCredentialResolver resolver,
    ISerilogDiagnosticContext diagnosticContext,
    IOptions<McpLoggingOptions> options,
    ILogger<McpRequestLoggingMiddleware> logger)
{
    private const int MaxBodyBytes = 256 * 1024;

    private readonly McpLoggingOptions _options = options.Value;

    public async Task InvokeAsync(HttpContext context)
    {
        if (!McpPaths.IsMcpPath(context.Request.Path) || HttpMethods.IsOptions(context.Request.Method))
        {
            await next(context);
            return;
        }

        var resolution = resolver.Resolve(context);
        var fingerprint = resolution.Credentials is null ? null : McpLogging.Fingerprint(resolution.Credentials.ApiKey);
        var messages = await ReadMessagesAsync(context);

        diagnosticContext.Set("AuthMethod", resolution.Method);

        if (fingerprint is not null)
            diagnosticContext.Set("KeyFingerprint", fingerprint);

        if (messages.Count > 0)
        {
            diagnosticContext.Set("McpMethod", string.Join(",", messages.Select(m => m.Method).Distinct()));

            var tools = messages.Where(m => m.ToolName is not null).Select(m => m.ToolName).Distinct().ToList();

            if (tools.Count > 0)
                diagnosticContext.Set("ToolName", string.Join(",", tools));
        }

        using (LogContext.PushProperty("AuthMethod", resolution.Method))
        using (LogContext.PushProperty("KeyFingerprint", fingerprint))
        {
            foreach (var message in messages)
            {
                var level = IsChatter(message.Method) ? LogLevel.Debug : LogLevel.Information;

                logger.Log(
                    level,
                    "MCP {McpMethod} received (id {McpRequestId}, tool {ToolName}, client {McpClient}) {@Arguments}",
                    message.Method, message.Id, message.ToolName, message.ClientInfo, message.Arguments);
            }

            if (resolution.Credentials is null)
            {
                logger.LogInformation(
                    "MCP request without usable credentials ({AuthMethod}); answering 401 so the client can start sign-in",
                    resolution.Method);
            }

            await next(context);
        }
    }

    private static bool IsChatter(string method)
        => method.StartsWith("notifications/", StringComparison.Ordinal) || method == "ping";

    private async Task<IReadOnlyList<McpMessageInfo>> ReadMessagesAsync(HttpContext context)
    {
        var request = context.Request;

        if (!HttpMethods.IsPost(request.Method)
            || request.ContentLength is null or <= 0 or > MaxBodyBytes
            || request.ContentType is null
            || !request.ContentType.Contains("json", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        try
        {
            request.EnableBuffering();

            using var buffer = new MemoryStream((int)request.ContentLength.Value);
            await request.Body.CopyToAsync(buffer, context.RequestAborted);
            request.Body.Position = 0;

            using var document = JsonDocument.Parse(buffer.GetBuffer().AsMemory(0, (int)buffer.Length));
            var messages = new List<McpMessageInfo>();

            if (document.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var element in document.RootElement.EnumerateArray())
                    Collect(element, messages);
            }
            else
            {
                Collect(document.RootElement, messages);
            }

            return messages;
        }
        catch (JsonException)
        {
            logger.LogDebug("MCP request body is not valid JSON; not parsed for logging");
            return [];
        }
        finally
        {
            if (request.Body.CanSeek)
                request.Body.Position = 0;
        }
    }

    private void Collect(JsonElement element, List<McpMessageInfo> messages)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty("method", out var methodElement)
            || methodElement.ValueKind != JsonValueKind.String)
        {
            return; // a response from the client to a server request: nothing to log
        }

        var method = methodElement.GetString()!;
        var id = element.TryGetProperty("id", out var idElement)
                 && (idElement.ValueKind == JsonValueKind.String || idElement.ValueKind == JsonValueKind.Number)
            ? idElement.ToString()
            : null;

        string? toolName = null;
        string? clientInfo = null;
        Dictionary<string, string>? arguments = null;

        if (element.TryGetProperty("params", out var parameters) && parameters.ValueKind == JsonValueKind.Object)
        {
            if (method == "tools/call")
            {
                toolName = parameters.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String
                    ? name.GetString()
                    : null;

                if (parameters.TryGetProperty("arguments", out var args) && args.ValueKind == JsonValueKind.Object)
                    arguments = Summarize(args);
            }
            else if (method == "initialize"
                     && parameters.TryGetProperty("clientInfo", out var info) && info.ValueKind == JsonValueKind.Object)
            {
                var clientName = info.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
                var clientVersion = info.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                clientInfo = McpLogging.Truncate($"{clientName} {clientVersion}".Trim(), 100);
            }
        }

        messages.Add(new McpMessageInfo(method, id, toolName, arguments, clientInfo));
    }

    private Dictionary<string, string> Summarize(JsonElement arguments)
    {
        var result = new Dictionary<string, string>();

        foreach (var property in arguments.EnumerateObject())
        {
            result[property.Name] =
                McpLogging.IsSensitiveName(property.Name) ? "[redacted]"
                : !_options.LogToolArguments ? "[omitted]"
                : McpLogging.Truncate(
                    property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : property.Value.GetRawText(),
                    _options.MaxValueLength);
        }

        return result;
    }
}
