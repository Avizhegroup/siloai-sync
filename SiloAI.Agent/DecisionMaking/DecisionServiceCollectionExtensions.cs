using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SiloAI.Application.Shared.Contracts.DecisionMaking;

namespace SiloAI.Agent.DecisionMaking;

public static class DecisionServiceCollectionExtensions
{
    public static IServiceCollection AddDecisionServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<DecisionOptions>(configuration.GetSection(DecisionOptions.SectionName));
        services.AddHttpClient<IDecisionService, HttpDecisionService>();

        return services;
    }
}
