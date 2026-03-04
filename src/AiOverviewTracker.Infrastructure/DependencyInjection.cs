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
        services.Configure<DetectionRulesOptions>(configuration.GetSection(DetectionRulesOptions.SectionName));
        services.Configure<RunnerOptions>(configuration.GetSection(RunnerOptions.SectionName));
        services.Configure<GeminiOptions>(configuration.GetSection(GeminiOptions.SectionName));
        services.Configure<ProxyOptions>(configuration.GetSection(ProxyOptions.SectionName));
        services.Configure<CaptchaOptions>(configuration.GetSection(CaptchaOptions.SectionName));
        services.Configure<ArtifactsOptions>(configuration.GetSection(ArtifactsOptions.SectionName));

        services.AddDbContext<TrackerDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("Postgres")));

        services.AddScoped<ITrackerDbContext>(sp => sp.GetRequiredService<TrackerDbContext>());

        services.AddHttpClient<IQueryGenerator, GeminiQueryGenerator>();
        services.AddHttpClient<ISiteContentExtractor, SiteContentExtractor>();

        services.AddScoped<IAiOverviewDetector, AiOverviewDetector>();
        services.AddSingleton<IProxyProvider, StaticProxyProvider>();
        services.AddSingleton<ICaptchaSolver, DisabledCaptchaSolver>();
        services.AddSingleton<IBlockDetector, SimpleBlockDetector>();
        services.AddScoped<IGoogleSearchRunner, GoogleSearchRunner>();
        services.AddSingleton<IArtifactStorage, ArtifactStorageService>();
        services.AddSingleton<IExcelReportBuilder, ExcelReportBuilder>();

        return services;
    }
}

