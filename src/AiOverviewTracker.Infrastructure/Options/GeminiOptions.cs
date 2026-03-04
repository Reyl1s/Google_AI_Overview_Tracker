namespace AiOverviewTracker.Infrastructure.Options;

public sealed class GeminiOptions
{
    public const string SectionName = "Gemini";
    public string Model { get; set; } = "gemini-3-flash-preview";
    public string? BaseUrl { get; set; } = "https://generativelanguage.googleapis.com";
}
