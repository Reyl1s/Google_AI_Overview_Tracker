namespace AiOverviewTracker.Infrastructure.Options;

public sealed class RunnerOptions
{
    public const string SectionName = "Runner";
    public int TimeoutMs { get; set; } = 60000;
    public int RetryCount { get; set; } = 1;
    public bool Headless { get; set; } = true;
}
