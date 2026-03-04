namespace AiOverviewTracker.Infrastructure.Options;

public sealed class DetectionRulesOptions
{
    public const string SectionName = "DetectionRules";
    public string DetectorVersion { get; set; } = "v1";
}
