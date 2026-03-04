using AiOverviewTracker.Domain.Models;

namespace AiOverviewTracker.Domain.Interfaces;

public interface IGoogleSearchRunner
{
    Task<SearchResult> RunAsync(string query, string host, RunParams runParams, IProxyProvider proxyProvider, CancellationToken ct);
}
