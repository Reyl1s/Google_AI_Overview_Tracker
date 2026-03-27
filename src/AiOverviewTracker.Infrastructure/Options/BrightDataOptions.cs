namespace AiOverviewTracker.Infrastructure.Options;

public sealed class BrightDataOptions
{
    public const string SectionName = "BrightData";

    public string ApiUrl { get; set; } = "https://api.brightdata.com/request";
    public string Format { get; set; } = "json";
    public string DataFormat { get; set; } = "parsed";
    public string GoogleSearchBaseUrl { get; set; } = "https://www.google.com/search";
    public int RequestTimeoutSeconds { get; set; } = 45;
}
