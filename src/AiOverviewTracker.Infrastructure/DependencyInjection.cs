using AiOverviewTracker.Application.Abstractions;
using AiOverviewTracker.Domain.Interfaces;
using AiOverviewTracker.Infrastructure.Options;
using AiOverviewTracker.Infrastructure.Persistence;
using AiOverviewTracker.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AiOverviewTracker.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<GeminiOptions>(configuration.GetSection(GeminiOptions.SectionName));
        services.Configure<BrightDataOptions>(configuration.GetSection(BrightDataOptions.SectionName));
        services.Configure<ArtifactsOptions>(configuration.GetSection(ArtifactsOptions.SectionName));

        services.AddDbContext<TrackerDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("Postgres")));

        services.AddScoped<ITrackerDbContext>(sp => sp.GetRequiredService<TrackerDbContext>());

        services.AddHttpClient<IQueryGenerator, GeminiQueryGenerator>();
        services.AddHttpClient<ISiteContentExtractor, SiteContentExtractor>();
        services.AddHttpClient<IGoogleSearchRunner, GoogleSearchRunner>((sp, client) =>
        {
            var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<BrightDataOptions>>().Value;
            client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
        });

        services.AddSingleton<IArtifactStorage, ArtifactStorageService>();
        services.AddSingleton<IExcelReportBuilder, ExcelReportBuilder>();

        return services;
    }
}

