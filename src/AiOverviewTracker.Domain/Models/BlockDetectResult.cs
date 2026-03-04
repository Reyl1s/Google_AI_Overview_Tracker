using AiOverviewTracker.Domain.Enums;

namespace AiOverviewTracker.Domain.Models;

public sealed record BlockDetectResult(
    CheckStatus? Status,
    string? Message);
