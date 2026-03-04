namespace AiOverviewTracker.Domain.Models;

public sealed record AiDetectResult(
    bool HasAiBlock,
    bool HasDomainInAiBlock,
    string DetectorVersion,
    string? Details);
