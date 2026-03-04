using AiOverviewTracker.Application;
using AiOverviewTracker.Application.Abstractions;
using AiOverviewTracker.Application.Contracts;
using AiOverviewTracker.Application.Services;
using AiOverviewTracker.Infrastructure;
using AiOverviewTracker.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddEnvironmentVariables();

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("./logs/app-.log", rollingInterval: RollingInterval.Day)
    .CreateLogger();

builder.Host.UseSerilog();

builder.Services.AddProblemDetails();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TrackerDbContext>();
    await db.Database.MigrateAsync();
}

app.MapPost("/run", async (
    [FromBody] RunRequestDto request,
    RunService runService,
    ILoggerFactory loggerFactory,
    CancellationToken ct) =>
{
    var logger = loggerFactory.CreateLogger("RunEndpoint");

    try
    {
        logger.LogInformation("Run started with {SiteCount} sites", request.Sites.Count);
        var (runId, excelBytes) = await runService.ExecuteAsync(request, ct);
        logger.LogInformation("Run completed: {RunId}", runId);

        return Results.File(
            excelBytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"report_{runId}.xlsx");
    }
    catch (RequestValidationException ex)
    {
        logger.LogWarning(ex, "Validation failed");
        return Results.BadRequest(new { error = ex.Message });
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Run failed");
        return Results.Problem(title: "Run failed", detail: ex.Message, statusCode: 500);
    }
});

app.Run();
