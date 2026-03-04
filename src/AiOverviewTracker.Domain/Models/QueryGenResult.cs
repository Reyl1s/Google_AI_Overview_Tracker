namespace AiOverviewTracker.Domain.Models;

public sealed record QueryGenResult(
    string Topic,
    IReadOnlyList<string> Queries);
