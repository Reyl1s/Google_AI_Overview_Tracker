using AiOverviewTracker.Application.Abstractions;
using AiOverviewTracker.Application.Contracts;
using AiOverviewTracker.Application.Services;
using AiOverviewTracker.Domain.Entities;
using AiOverviewTracker.Domain.Enums;
using AiOverviewTracker.Domain.Interfaces;
using AiOverviewTracker.Domain.Models;
using AiOverviewTracker.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AiOverviewTracker.Tests;

public sealed class RunServiceTests
{
    [Fact]
    public async Task ExecuteAsync_SavesRequestIdToQueryEntity()
    {
        var options = new DbContextOptionsBuilder<TrackerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var db = new TrackerDbContext(options);

        var service = new RunService(
            db,
            new StubQueryGenerator(),
            new StubGoogleSearchRunner(),
            new StubArtifactStorage(),
            new StubExcelReportBuilder(),
            new StubSiteContentExtractor(),
            NullLogger<RunService>.Instance);

        var request = new RunRequestDto
        {
            RunParams = new RunParamsDto
            {
                Geo = "RU",
                Language = "ru",
                Device = "desktop"
            },
            Sites =
            [
                new SiteInputDto
                {
                    Url = "https://example.com",
                    Queries = ["test query"]
                }
            ]
        };

        await service.ExecuteAsync(request, CancellationToken.None);

        var savedQuery = await db.Queries.SingleAsync(x => x.Text == "test query");
        savedQuery.RequestId.Should().Be("req_456");
        savedQuery.Source.Should().Be(QuerySource.Provided);
    }

    [Fact]
    public async Task ExecuteAsync_AllowsMissingRunParams()
    {
        var options = new DbContextOptionsBuilder<TrackerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var db = new TrackerDbContext(options);

        var service = new RunService(
            db,
            new StubQueryGenerator(),
            new StubGoogleSearchRunner(),
            new StubArtifactStorage(),
            new StubExcelReportBuilder(),
            new StubSiteContentExtractor(),
            NullLogger<RunService>.Instance);

        var request = new RunRequestDto
        {
            Sites =
            [
                new SiteInputDto
                {
                    Url = "https://example.com",
                    Queries = ["test query"]
                }
            ]
        };

        await service.ExecuteAsync(request, CancellationToken.None);

        var savedRun = await db.Runs.SingleAsync();
        savedRun.ParamsJson.Should().Be("null");
    }

    private sealed class StubGoogleSearchRunner : IGoogleSearchRunner
    {
        public Task<SearchResult> RunAsync(string query, string host, RunParams runParams, CancellationToken ct)
        {
            return Task.FromResult(new SearchResult(
                DateTime.UtcNow,
                CheckStatus.Completed,
                false,
                false,
                "req_456",
                null,
                "https://www.google.com/search?q=test",
                null,
                "not-found"));
        }
    }

    private sealed class StubArtifactStorage : IArtifactStorage
    {
        public string BuildRelativePath(Guid runId, string host, string query, string fileName) => fileName;
        public Task<string> SaveScreenshotAsync(Guid runId, string host, string query, byte[] screenshot, CancellationToken ct) => Task.FromResult("screenshot.jpeg");
        public Task<string> SaveMetaAsync(Guid runId, string host, string query, object meta, CancellationToken ct) => Task.FromResult("meta.json");
    }

    private sealed class StubExcelReportBuilder : IExcelReportBuilder
    {
        public byte[] Build(Guid runId, IReadOnlyCollection<CheckEntity> checks) => [1, 2, 3];
    }

    private sealed class StubSiteContentExtractor : ISiteContentExtractor
    {
        public Task<ExtractedSiteContent> ExtractAsync(string url, CancellationToken ct) => Task.FromResult(new ExtractedSiteContent(null, null, null, null));
    }

    private sealed class StubQueryGenerator : IQueryGenerator
    {
        public Task<QueryGenResult> GenerateAsync(SiteContext site, RunParams runParams, CancellationToken ct)
        {
            return Task.FromResult(new QueryGenResult(string.Empty, []));
        }
    }
}
