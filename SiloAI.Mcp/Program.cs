using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using Serilog;
using Serilog.Events;
using SiloAI.Mcp.Options;
using SiloAI.Mcp.Services;
using SiloAI.Mcp.Services.Logging;
using SiloAI.Mcp.Services.OAuth;
using SiloAI.Mcp.Tools;

// Bootstrap logger: records startup failures (bad configuration, missing key folder, port in use) before the
// real logger below is configured from appsettings.
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // ---- Logging: Serilog -> console, optional rolling file, Seq ----
    // Levels / overrides come from the "Serilog" section; Seq from "Seq:ServerUrl" / "Seq:ApiKey";
    // the file from "McpLogging:FilePath". Environment variables work too, e.g. Seq__ServerUrl.
    builder.Host.UseSerilog((context, services, configuration) =>
    {
        configuration
            .ReadFrom.Configuration(context.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", "SiloAI.Mcp")
            .Enrich.WithProperty("Environment", context.HostingEnvironment.EnvironmentName)
            .WriteTo.Console(
                outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}");

        var filePath = context.Configuration[$"{McpLoggingOptions.SectionName}:FilePath"];

        if (!string.IsNullOrWhiteSpace(filePath))
        {
            configuration.WriteTo.File(
                filePath,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                shared: true,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}");
        }

        var seqUrl = context.Configuration["Seq:ServerUrl"];

        if (!string.IsNullOrWhiteSpace(seqUrl))
        {
            var seqApiKey = context.Configuration["Seq:ApiKey"];
            configuration.WriteTo.Seq(seqUrl, apiKey: string.IsNullOrWhiteSpace(seqApiKey) ? null : seqApiKey);
        }
    });

    builder.Services
        .AddOptions<McpLoggingOptions>()
        .Bind(builder.Configuration.GetSection(McpLoggingOptions.SectionName));

    // ---- SiloAI API gateway: the knowledge-base tools forward to the existing SiloAI.Api ----
    builder.Services
        .AddOptions<SiloApiOptions>()
        .Bind(builder.Configuration.GetSection(SiloApiOptions.SectionName))
        .ValidateDataAnnotations()
        .ValidateOnStart();

    builder.Services.AddHttpContextAccessor();

    // ---- Sign-in for connectors that cannot send headers (Claude, ChatGPT): built-in OAuth 2.1 server ----
    builder.Services
        .AddOptions<McpOAuthOptions>()
        .Bind(builder.Configuration.GetSection(McpOAuthOptions.SectionName));

    var dataProtection = builder.Services.AddDataProtection().SetApplicationName("SiloAI.Mcp");
    var keysPath = builder.Configuration[$"{McpOAuthOptions.SectionName}:KeysPath"];

    if (!string.IsNullOrWhiteSpace(keysPath))
        dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));

    builder.Services.AddMemoryCache();
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddSingleton<OAuthTokenService>();
    builder.Services.AddSingleton<McpPublicUrls>();
    builder.Services.AddSingleton<McpCredentialResolver>();

    // Browser-based MCP clients (e.g. MCP Inspector) call discovery, token and MCP endpoints cross-origin.
    builder.Services.AddCors(cors => cors.AddDefaultPolicy(policy => policy
        .AllowAnyOrigin()
        .AllowAnyHeader()
        .AllowAnyMethod()
        .WithExposedHeaders("WWW-Authenticate", "Mcp-Session-Id")));

    builder.Services.AddHttpClient<SiloKnowledgeClient>((sp, http) =>
    {
        var options = sp.GetRequiredService<IOptions<SiloApiOptions>>().Value;
        http.BaseAddress = new Uri(options.BaseUrl.EndsWith('/') ? options.BaseUrl : options.BaseUrl + "/");
        http.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
    });

    // Add the MCP services: the transport to use (http) and the tools to register.
    var mcp = builder.Services
        .AddMcpServer()
        .WithHttpTransport(options =>
        {
            // Stateless mode is recommended for servers that don't need
            // server-to-client requests like sampling or elicitation.
            // See https://csharp.sdk.modelcontextprotocol.io/concepts/transports/transports.html for details.
            options.Stateless = true;
        })
        .WithTools<KnowledgeBaseTools>();

    // "search" + "fetch": the tool pair ChatGPT expects from a knowledge connector.
    if (builder.Configuration.GetValue("Mcp:EnableChatGptTools", true))
        mcp.WithTools<ChatGptCompatibilityTools>();

    var app = builder.Build();

    // One summary line per HTTP request (method, path, status, elapsed, client address, user agent, and — for
    // MCP calls — the MCP method, tool name, authentication method and key fingerprint added below).
    // The query string is not logged: OAuth requests carry state and PKCE values in it.
    app.UseSerilogRequestLogging(options =>
    {
        options.GetLevel = (http, _, exception) =>
            exception is not null || http.Response.StatusCode >= 500 ? LogEventLevel.Error
            : http.Request.Path.StartsWithSegments("/health") ? LogEventLevel.Verbose
            : http.Response.StatusCode == StatusCodes.Status401Unauthorized ? LogEventLevel.Information // normal: starts OAuth sign-in
            : http.Response.StatusCode >= 400 ? LogEventLevel.Warning
            : LogEventLevel.Information;

        options.EnrichDiagnosticContext = (diagnosticContext, http) =>
        {
            diagnosticContext.Set("RequestHost", http.Request.Host.Value);
            diagnosticContext.Set("ClientIp", http.Connection.RemoteIpAddress?.ToString());
            diagnosticContext.Set("UserAgent", http.Request.Headers.UserAgent.ToString());
        };
    });

    app.UseHttpsRedirection();
    app.UseCors();

    // Logs each JSON-RPC message of an MCP request (method, tool, arguments, client) and tags the request
    // with how the caller authenticated; then challenges requests without credentials (401 + WWW-Authenticate).
    app.UseMiddleware<McpRequestLoggingMiddleware>();
    app.UseMiddleware<McpAuthenticationMiddleware>();

    // Connectors (Claude, ChatGPT) are normally given ".../mcp"; the root path stays mapped so existing
    // clients configured with "https://<host>/" keep working.
    app.MapMcp("/mcp");
    app.MapMcp();

    // OAuth discovery, dynamic client registration, sign-in page and token endpoint.
    app.MapMcpOAuth();

    // Plain GET for checking that the site is up and reachable (browser, uptime monitor, firewall test).
    app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "SiloAI.Mcp terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}
