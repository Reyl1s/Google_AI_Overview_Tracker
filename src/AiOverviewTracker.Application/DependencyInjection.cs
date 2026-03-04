using AiOverviewTracker.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace AiOverviewTracker.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<RunService>();
        return services;
    }
}
