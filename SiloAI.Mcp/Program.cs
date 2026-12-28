using Microsoft.Extensions.Options;
using SiloAI.Mcp.Options;
using SiloAI.Mcp.Services;
using SiloAI.Mcp.Tools;

var builder = WebApplication.CreateBuilder(args);

// ---- SiloAI API gateway: the knowledge-base tools forward to the existing SiloAI.Api ----
builder.Services
    .AddOptions<SiloApiOptions>()
    .Bind(builder.Configuration.GetSection(SiloApiOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddHttpContextAccessor();

builder.Services.AddHttpClient<SiloKnowledgeClient>((sp, http) =>
{
    var options = sp.GetRequiredService<IOptions<SiloApiOptions>>().Value;
    http.BaseAddress = new Uri(options.BaseUrl.EndsWith('/') ? options.BaseUrl : options.BaseUrl + "/");
    http.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
});

// Add the MCP services: the transport to use (http) and the tools to register.
builder.Services
    .AddMcpServer()
    .WithHttpTransport(options =>
    {
        // Stateless mode is recommended for servers that don't need
        // server-to-client requests like sampling or elicitation.
        // See https://csharp.sdk.modelcontextprotocol.io/concepts/transports/transports.html for details.
        options.Stateless = true;
    })
    .WithTools<KnowledgeBaseTools>();

var app = builder.Build();
app.MapMcp();
app.UseHttpsRedirection();

app.Run();
