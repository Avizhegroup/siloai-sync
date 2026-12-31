using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SiloAI.Agent.DecisionMaking;
using SiloAI.Application.Api.Services;
using SiloAI.Application.Shared.Contracts.RetrievalGate;

namespace SiloAI.Application.Api;

public static class ApplicationAiApiServices
{
    public static IServiceCollection AddApplicationAiApiServices(this IServiceCollection services
        , IConfiguration configuration)
    {
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(ApplicationAiApiServices).Assembly));

        // Fills CustomerId / OwnerId / Username from the authenticated caller (ICustomerContext).
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(Behaviors.CallerBindingBehavior<,>));

        services.AddScoped<IPricingEngine, PricingEngine>();

        services.AddScoped<ICreditLedgerService, CreditLedgerService>();

        services.AddScoped<IAiModelResolver, AiModelResolver>();

        services.AddScoped<ISpeechModelService, SpeechModelService>();

        services.AddScoped<ISpeechToTextService, OpenAISpeechToTextService>();

        services.AddScoped<ITextToSpeechService, OpenAITextToSpeechService>();

        services.AddScoped<ISpeechBillingService, SpeechBillingService>();

        services.AddScoped<IRagVoiceChatService, RagVoiceChatService>();

        // Video generation: jobs are rendered by the provider over minutes, so a background worker sends,
        // polls, stores and bills them (see docs/Video-Generation.md).
        services.AddOptions<VideoGenerationOptions>();
        services.AddSingleton<IVideoFileStore, DiskVideoFileStore>();
        services.AddScoped<IVideoJobProcessor, VideoJobProcessor>();

        if (configuration.GetValue<bool>("VideoGeneration:IsCheckServiceEnable"))
        {
            services.AddHostedService<VideoGenerationWorker>();
        }

        services.AddDecisionServices(configuration);

        services.AddScoped<IRagRetrievalGate, RagRetrievalGate>();

        return services;
    }
}
