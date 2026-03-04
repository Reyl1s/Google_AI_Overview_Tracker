using AiOverviewTracker.Domain.Models;

namespace AiOverviewTracker.Domain.Interfaces;

public interface IQueryGenerator
{
    Task<QueryGenResult> GenerateAsync(SiteContext site, RunParams runParams, CancellationToken ct);
}
