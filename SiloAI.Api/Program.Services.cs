using SiloAI.Agent.Chat;
using SiloAI.Agent.Rag;
using SiloAI.Agent.Tasks;
using SiloAI.Api.Auth;
using SiloAI.Application.Api;
using SiloAI.Application.Api.Features;
using SiloAI.Identity.Server;
using Microsoft.OpenApi.Models;
using Serilog;
using SiloAI.Api;
using SiloAI.Agent;

public static partial class Program
{
    public static IServiceCollection ConfigureAiApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSiloSerilog(configuration);

        services.AddAiDomainsServices(configuration);

        services.AddAiIdentityServerServices();

        services.AddAuthentication()
            .AddScheme<ApiKeyAuthenticationOptions, ApiKeyAuthenticationHandler>(
                ApiKeyAuthenticationHandler.SchemeName,
                _ => { });

        // One source of truth for "who is calling" (customer id / owner key / username).
        services.AddHttpContextAccessor();
        services.AddScoped<SiloAI.Application.Shared.Contracts.Customers.ICustomerContext, SiloAI.Api.Infrastructure.HttpCustomerContext>();

        services.AddScoped<ChatAgentService>();

        services.AddScoped<AgentFileTaskService>();
        services.AddScoped<IImageAnalysisService>(sp => sp.GetRequiredService<AgentFileTaskService>());

        services.AddScoped<SiloAI.Agent.ImageGeneration.IImageBackend, SiloAI.Agent.ImageGeneration.HttpImageBackend>();

        services.AddScoped<SiloAI.Agent.ImageGeneration.IImageGenerationAgentService, SiloAI.Agent.ImageGeneration.ImageGenerationAgentService>();

        services.AddScoped<SiloAI.Agent.VideoGeneration.IVideoBackend, SiloAI.Agent.VideoGeneration.HttpVideoBackend>();

        services.Configure<SiloAI.Application.Api.Services.VideoGenerationOptions>(
            configuration.GetSection(SiloAI.Application.Api.Services.VideoGenerationOptions.SectionName));

        services.Configure<SiloAI.Agent.VideoGeneration.VideoBackendOptions>(
            configuration.GetSection(SiloAI.Application.Api.Services.VideoGenerationOptions.SectionName));

        services.AddSingleton<ChatAgentCache>();

        services.AddScoped<AiCostCalculator>();

        services.AddRagServices(configuration);

        services.AddApplicationAiApiServices(configuration);

        // Customer-owned RAG data and related accounts (see docs/RAG-Chat-Guide.md, "Related accounts").
        services.AddScoped<IRelatedAccountResolver, RelatedAccountResolver>();
        services.AddScoped<ICustomerDataPurgeService, CustomerDataPurgeService>();

        services.AddAuthorization(options => options.AddPolicy(
            SiloAI.Api.Controllers.RetrievalGateController.AdminRolePolicy,
            policy => policy.RequireAssertion(context => context.User.Claims.Any(c =>
                (c.Type == "role" || c.Type == System.Security.Claims.ClaimTypes.Role) && c.Value == "Admin"))));

        services.AddControllers(options => options.Filters.Add<SiloAI.Api.Infrastructure.RelatedAccountResourceFilter>());

        services.AddEndpointsApiExplorer();

        services.AddSwaggerGen(options =>
        {
            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Admin JWT token — obtained from POST /admin/auth/login"
            });

            options.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
            {
                Name = "X-Api-Key",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.ApiKey
            });

            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = "ApiKey"
                        }
                    },
                    Array.Empty<string>()
                }
            });
        });

        return services;
    }
}

