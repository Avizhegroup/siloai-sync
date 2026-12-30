using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SiloAI.Application.Shared.Contracts.DecisionMaking;

namespace SiloAI.Agent.DecisionMaking;

public static class DecisionServiceCollectionExtensions
{
    public static IServiceCollection AddDecisionServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpClient<IDecisionService, HttpDecisionService>();

        return services;
    }
}
