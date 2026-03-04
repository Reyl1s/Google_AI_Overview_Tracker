namespace AiOverviewTracker.Domain.Models;

public sealed record SiteContext(
    string Url,
    string? Topic,
    string? Title,
    string? Description,
    string? H1,
    string? BodySnippet);
