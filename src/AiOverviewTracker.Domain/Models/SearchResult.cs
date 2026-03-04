using AiOverviewTracker.Domain.Enums;

namespace AiOverviewTracker.Domain.Models;

public sealed record SearchResult(
    DateTime CheckedAtUtc,
    CheckStatus Status,
    bool HasAiBlock,
    bool HasDomainInAiBlock,
    string? ErrorMessage,
    string? DetectorVersion,
    string GoogleUrl,
    byte[]? ScreenshotBytes,
    string? Details);
