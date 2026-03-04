using AiOverviewTracker.Domain.Entities;
using AiOverviewTracker.Domain.Enums;
using AiOverviewTracker.Infrastructure.Services;
using ClosedXML.Excel;
using FluentAssertions;

using Xunit;


namespace AiOverviewTracker.Tests;

public sealed class ExcelReportBuilderTests
{
    [Fact]
    public void Build_GeneratesExpectedSheets()
    {
        var builder = new ExcelReportBuilder();
        var runId = Guid.NewGuid();

        var site = new SiteEntity { Id = Guid.NewGuid(), Url = "https://example.com", Host = "example.com" };
        var query = new QueryEntity { Id = Guid.NewGuid(), SiteId = site.Id, Text = "best coffee grinder" };
        var check = new CheckEntity
        {
            Id = Guid.NewGuid(),
            RunId = runId,
            SiteId = site.Id,
            QueryId = query.Id,
            CheckedAtUtc = DateTime.UtcNow,
            HasAiBlock = true,
            HasDomainInAiBlock = true,
            Status = CheckStatus.Completed,
            Site = site,
            Query = query,
            Artifacts =
            [
                new ArtifactEntity { Id = Guid.NewGuid(), Type = ArtifactType.Screenshot, Path = "path/screenshot.png", CreatedAtUtc = DateTime.UtcNow }
            ]
        };

        var bytes = builder.Build(runId, new[] { check });

        bytes.Should().NotBeEmpty();
        using var stream = new MemoryStream(bytes);
        using var workbook = new XLWorkbook(stream);

        workbook.Worksheets.Contains("Checks").Should().BeTrue();
        workbook.Worksheets.Contains("Summary").Should().BeTrue();
        workbook.Worksheets.Contains("Hits").Should().BeTrue();
    }
}
