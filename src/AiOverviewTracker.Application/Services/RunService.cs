using System.Text.Json;
using AiOverviewTracker.Application.Abstractions;
using AiOverviewTracker.Application.Contracts;
using AiOverviewTracker.Domain.Entities;
using AiOverviewTracker.Domain.Enums;
using AiOverviewTracker.Domain.Interfaces;
using AiOverviewTracker.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AiOverviewTracker.Application.Services;

public sealed class RunService(
    ITrackerDbContext db,
    IQueryGenerator queryGenerator,
    IGoogleSearchRunner googleSearchRunner,
    IArtifactStorage artifactStorage,
    IExcelReportBuilder excelReportBuilder,
    ISiteContentExtractor siteContentExtractor,
    ILogger<RunService> logger)
{
    private const int MaxConcurrency = 100;
    private const int TargetQueryCount = 100;

    public async Task<(Guid RunId, byte[] ExcelBytes)> ExecuteAsync(RunRequestDto request, CancellationToken ct)
    {
        ValidateRequest(request);

        var runParams = new RunParams(
            request.RunParams?.Geo,
            request.RunParams?.Language,
            request.RunParams?.Device);

        var run = new RunEntity
        {
            Id = Guid.NewGuid(),
            CreatedAtUtc = DateTime.UtcNow,
            ParamsJson = JsonSerializer.Serialize(request.RunParams),
            Status = RunStatus.Running
        };

        db.Runs.Add(run);

        var siteRecords = new List<(SiteEntity Site, List<QueryEntity> Queries)>();
        
        foreach (var siteInput in request.Sites)
        {
            var host = new Uri(siteInput.Url).Host;
            var site = new SiteEntity
            {
                Id = Guid.NewGuid(),
                RunId = run.Id,
                Url = siteInput.Url,
                Host = host,
                Topic = siteInput.Topic
            };
            db.Sites.Add(site);
        
            QuerySource source;
            List<string> queryTexts;
            if (siteInput.Queries is { Count: > 0 })
            {
                source = QuerySource.Provided;
                queryTexts = NormalizeQueries(siteInput.Queries, TargetQueryCount);
            }
            else
            {
                var extracted = await siteContentExtractor.ExtractAsync(siteInput.Url, ct);
                var siteContext = new SiteContext(siteInput.Url, siteInput.Topic, extracted.Title, extracted.Description, extracted.H1, extracted.BodySnippet);
                var generated = await queryGenerator.GenerateAsync(siteContext, runParams, ct);
                source = string.IsNullOrWhiteSpace(siteInput.Topic) ? QuerySource.SiteContent : QuerySource.Topic;
                queryTexts = NormalizeQueries(generated.Queries, TargetQueryCount);
            }
        
            var queryEntities = queryTexts.Select(text => new QueryEntity
            {
                Id = Guid.NewGuid(),
                SiteId = site.Id,
                Text = text,
                Source = source
            }).ToList();
        
            db.Queries.AddRange(queryEntities);
            siteRecords.Add((site, queryEntities));
        }
        
        await db.SaveChangesAsync(ct);

        var checks = new List<CheckEntity>();
        var queryRequestIds = new Dictionary<Guid, string>();
        var semaphore = new SemaphoreSlim(MaxConcurrency, MaxConcurrency);
        var tasks = new List<Task>();
        var completedChecks = 0;

        foreach (var (site, queries) in siteRecords)
        {
            foreach (var query in queries)
            {
                await semaphore.WaitAsync(ct);
                tasks.Add(Task.Run(async () =>
                                   {
                                       try
                                       {
                                           var result = await googleSearchRunner.RunAsync(query.Text, site.Host, runParams, ct);
                                           var check = new CheckEntity
                                           {
                                               Id = Guid.NewGuid(),
                                               RunId = run.Id,
                                               SiteId = site.Id,
                                               QueryId = query.Id,
                                               CheckedAtUtc = result.CheckedAtUtc,
                                               HasAiBlock = result.HasAiBlock,
                                               HasDomainInAiBlock = result.HasDomainInAiBlock,
                                               Status = result.Status,
                                               ErrorMessage = result.ErrorMessage
                                           };

                                           lock (checks)
                                           {
                                               checks.Add(check);
                                           }

                                           if (!string.IsNullOrWhiteSpace(result.RequestId))
                                           {
                                               lock (queryRequestIds)
                                               {
                                                   queryRequestIds[query.Id] = result.RequestId;
                                               }
                                           }

                                           if (result is { HasAiBlock: true, HasDomainInAiBlock: true })
                                           {
                                               // var screenshotPath = await artifactStorage.SaveScreenshotAsync(run.Id, site.Host, query.Text, result.ScreenshotBytes, ct);
                                               var metaPath = await artifactStorage.SaveMetaAsync(run.Id, site.Host, query.Text, new
                                               {
                                                   runId = run.Id,
                                                   siteUrl = site.Url,
                                                   host = site.Host,
                                                   query = query.Text,
                                                   checkedAtUtc = result.CheckedAtUtc,
                                                   googleUrl = result.GoogleUrl,
                                                   runParams = request.RunParams
                                               }, ct);

                                               lock (checks)
                                               {
                                                   // check.Artifacts.Add(new ArtifactEntity
                                                   // {
                                                   //     Id = Guid.NewGuid(),
                                                   //     CheckId = check.Id,
                                                   //     Type = ArtifactType.Screenshot,
                                                   //     Path = screenshotPath,
                                                   //     CreatedAtUtc = DateTime.UtcNow
                                                   // });
                                                   check.Artifacts.Add(new ArtifactEntity
                                                   {
                                                       Id = Guid.NewGuid(),
                                                       CheckId = check.Id,
                                                       Type = ArtifactType.Meta,
                                                       Path = metaPath,
                                                       CreatedAtUtc = DateTime.UtcNow
                                                   });
                                               }
                                           }
                        
                                           var current = Interlocked.Increment(ref completedChecks);
                                           if ((current % 50) == 0)
                                           {
                                               logger.LogInformation("Run {RunId}: completed {CompletedChecks} checks", run.Id, current);
                                           }
                                       }
                                       catch (Exception ex)
                                       {
                                           lock (checks)
                                           {
                                               checks.Add(new CheckEntity
                                               {
                                                   Id = Guid.NewGuid(),
                                                   RunId = run.Id,
                                                   SiteId = site.Id,
                                                   QueryId = query.Id,
                                                   CheckedAtUtc = DateTime.UtcNow,
                                                   HasAiBlock = false,
                                                   HasDomainInAiBlock = false,
                                                   Status = CheckStatus.Error,
                                                   ErrorMessage = ex.Message
                                               });
                                           }
                                       }
                                       finally
                                       {
                                           semaphore.Release();
                                       }
                                   }, ct));
            }
        }

        await Task.WhenAll(tasks);

        foreach (var (_, queries) in siteRecords)
        {
            foreach (var query in queries)
            {
                if (queryRequestIds.TryGetValue(query.Id, out var requestId))
                {
                    query.RequestId = requestId;
                }
            }
        }

        db.Checks.AddRange(checks);
        var artifacts = checks.SelectMany(x => x.Artifacts).ToList();
        if (artifacts.Count > 0)
        {
            db.Artifacts.AddRange(artifacts);
        }

        run.Status = RunStatus.Completed;
        run.FinishedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        var persistedChecks = await db.Checks
            .AsNoTracking()
            .Include(x => x.Site)
            .Include(x => x.Query)
            .Include(x => x.Artifacts)
            .Where(x => x.RunId == run.Id)
            .OrderBy(x => x.Site.Host)
            .ThenBy(x => x.Query.Text)
            .ToListAsync(ct);

        var excel = excelReportBuilder.Build(run.Id, persistedChecks);
        return (run.Id, excel);
    }

    private static void ValidateRequest(RunRequestDto request)
    {
        if (request.Sites is null || request.Sites.Count == 0)
        {
            throw new RequestValidationException("sites must contain at least one site.");
        }

        foreach (var site in request.Sites)
        {
            if (string.IsNullOrWhiteSpace(site.Url) || !Uri.TryCreate(site.Url, UriKind.Absolute, out _))
            {
                throw new RequestValidationException($"Invalid site url: '{site.Url}'.");
            }

            if (site.Queries is { Count: 0 })
            {
                throw new RequestValidationException($"Site '{site.Url}' has mode C but queries are empty.");
            }
        }
    }

    private static List<string> NormalizeQueries(IReadOnlyCollection<string> input, int targetCount)
    {
        var normalized = input
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return normalized.Count < 1 ? throw new RequestValidationException("Mode C requires at least one query.") : normalized.Take(targetCount).ToList();
    }
}
