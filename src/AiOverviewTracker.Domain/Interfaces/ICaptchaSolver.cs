namespace AiOverviewTracker.Domain.Interfaces;

public interface ICaptchaSolver
{
    bool IsEnabled { get; }
    Task<bool> TrySolveAsync(CancellationToken ct);
}
