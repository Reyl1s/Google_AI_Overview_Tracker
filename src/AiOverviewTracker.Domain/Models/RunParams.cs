namespace AiOverviewTracker.Domain.Models;

public sealed record RunParams(
    string Geo,
    string Language,
    string Device,
    int MaxConcurrency);
