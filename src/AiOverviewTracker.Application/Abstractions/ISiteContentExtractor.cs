namespace AiOverviewTracker.Application.Abstractions;

public interface ISiteContentExtractor
{
    Task<ExtractedSiteContent> ExtractAsync(string url, CancellationToken ct);
}

public sealed record ExtractedSiteContent(string? Title, string? Description, string? H1, string? BodySnippet);
