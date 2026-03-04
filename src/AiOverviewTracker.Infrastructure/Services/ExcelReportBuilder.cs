using AiOverviewTracker.Application.Abstractions;
using AiOverviewTracker.Domain.Entities;
using AiOverviewTracker.Domain.Enums;
using ClosedXML.Excel;

namespace AiOverviewTracker.Infrastructure.Services;

public sealed class ExcelReportBuilder : IExcelReportBuilder
{
    public byte[] Build(Guid runId, IReadOnlyCollection<CheckEntity> checks)
    {
        using var wb = new XLWorkbook();
        BuildChecksSheet(wb, checks);
        BuildSummarySheet(wb, checks);
        BuildHitsSheet(wb, checks);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static void BuildChecksSheet(XLWorkbook wb, IReadOnlyCollection<CheckEntity> checks)
    {
        var ws = wb.Worksheets.Add("Checks");
        var headers = new[]
        {
            "SiteUrl", "Host", "Query", "CheckedAtUtc", "HasAiBlock", "HasDomainInAiBlock", "Status", "ErrorMessage", "ScreenshotPath"
        };

        for (var i = 0; i < headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = headers[i];
            ws.Cell(1, i + 1).Style.Font.Bold = true;
        }

        var row = 2;
        foreach (var c in checks)
        {
            ws.Cell(row, 1).Value = c.Site.Url;
            ws.Cell(row, 2).Value = c.Site.Host;
            ws.Cell(row, 3).Value = c.Query.Text;
            ws.Cell(row, 4).Value = c.CheckedAtUtc;
            ws.Cell(row, 4).Style.DateFormat.Format = "yyyy-mm-dd hh:mm:ss";
            ws.Cell(row, 5).Value = c.HasAiBlock;
            ws.Cell(row, 6).Value = c.HasDomainInAiBlock;
            ws.Cell(row, 7).Value = c.Status.ToString();
            ws.Cell(row, 8).Value = c.ErrorMessage;
            ws.Cell(row, 9).Value = c.Artifacts.FirstOrDefault(a => a.Type == ArtifactType.Screenshot)?.Path;
            row++;
        }

        ws.Columns().AdjustToContents();
    }

    private static void BuildSummarySheet(XLWorkbook wb, IReadOnlyCollection<CheckEntity> checks)
    {
        var ws = wb.Worksheets.Add("Summary");
        var headers = new[]
        {
            "Host", "TotalQueries", "AiBlockCount", "AiBlockPercent", "DomainHitCount", "DomainHitPercent", "BlockedCount", "CaptchaCount", "ErrorCount"
        };

        for (var i = 0; i < headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = headers[i];
            ws.Cell(1, i + 1).Style.Font.Bold = true;
        }

        var grouped = checks.GroupBy(x => x.Site.Host).OrderBy(x => x.Key);
        var row = 2;
        foreach (var group in grouped)
        {
            var total = group.Count();
            var ai = group.Count(x => x.HasAiBlock);
            var hit = group.Count(x => x.HasDomainInAiBlock);
            var blocked = group.Count(x => x.Status == CheckStatus.Blocked);
            var captcha = group.Count(x => x.Status == CheckStatus.CaptchaRequired);
            var errors = group.Count(x => x.Status == CheckStatus.Error);

            ws.Cell(row, 1).Value = group.Key;
            ws.Cell(row, 2).Value = total;
            ws.Cell(row, 3).Value = ai;
            ws.Cell(row, 4).Value = total == 0 ? 0 : (double)ai / total;
            ws.Cell(row, 4).Style.NumberFormat.Format = "0.00%";
            ws.Cell(row, 5).Value = hit;
            ws.Cell(row, 6).Value = total == 0 ? 0 : (double)hit / total;
            ws.Cell(row, 6).Style.NumberFormat.Format = "0.00%";
            ws.Cell(row, 7).Value = blocked;
            ws.Cell(row, 8).Value = captcha;
            ws.Cell(row, 9).Value = errors;
            row++;
        }

        ws.Columns().AdjustToContents();
    }

    private static void BuildHitsSheet(XLWorkbook wb, IReadOnlyCollection<CheckEntity> checks)
    {
        var ws = wb.Worksheets.Add("Hits");
        var headers = new[] { "Host", "Query", "CheckedAtUtc", "ScreenshotPath" };

        for (var i = 0; i < headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = headers[i];
            ws.Cell(1, i + 1).Style.Font.Bold = true;
        }

        var row = 2;
        foreach (var c in checks.Where(x => x.HasAiBlock && x.HasDomainInAiBlock))
        {
            ws.Cell(row, 1).Value = c.Site.Host;
            ws.Cell(row, 2).Value = c.Query.Text;
            ws.Cell(row, 3).Value = c.CheckedAtUtc;
            ws.Cell(row, 3).Style.DateFormat.Format = "yyyy-mm-dd hh:mm:ss";
            ws.Cell(row, 4).Value = c.Artifacts.FirstOrDefault(a => a.Type == ArtifactType.Screenshot)?.Path;
            row++;
        }

        ws.Columns().AdjustToContents();
    }
}
