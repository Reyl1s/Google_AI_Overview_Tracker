using AiOverviewTracker.Domain.Models;

namespace AiOverviewTracker.Domain.Interfaces;

public interface IBlockDetector
{
    Task<BlockDetectResult> DetectAsync(string html, CancellationToken ct);
}
