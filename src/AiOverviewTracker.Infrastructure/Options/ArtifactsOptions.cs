namespace AiOverviewTracker.Infrastructure.Options;

public sealed class ArtifactsOptions
{
    public const string SectionName = "Artifacts";
    public string Root { get; set; } = "/data/artifacts";
}
