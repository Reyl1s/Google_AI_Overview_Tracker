using AiOverviewTracker.Domain.Entities;
using AiOverviewTracker.Domain.Models;

namespace AiOverviewTracker.Application.Abstractions;

public interface IArtifactStorage
{
    string BuildRelativePath(Guid runId, string host, string query, string fileName);
    Task<string> SaveScreenshotAsync(Guid runId, string host, string query, byte[] screenshot, CancellationToken ct);
    Task<string> SaveMetaAsync(Guid runId, string host, string query, object meta, CancellationToken ct);
}
