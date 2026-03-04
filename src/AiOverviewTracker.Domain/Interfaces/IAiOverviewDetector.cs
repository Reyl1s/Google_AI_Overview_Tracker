using Microsoft.Playwright;
using AiOverviewTracker.Domain.Models;

namespace AiOverviewTracker.Domain.Interfaces;

public interface IAiOverviewDetector
{
    Task<AiDetectResult> DetectAsync(IPage page, string host, CancellationToken ct);
}
