namespace AiOverviewTracker.Application.Contracts;

public sealed class RunRequestDto
{
    public RunParamsDto RunParams { get; set; } = new();
    public List<SiteInputDto> Sites { get; set; } = new();
}

public sealed class RunParamsDto
{
    public string Geo { get; set; } = "TH";
    public string Language { get; set; } = "en";
    public string Device { get; set; } = "desktop";
    public int MaxConcurrency { get; set; } = 2;
}

public sealed class SiteInputDto
{
    public string Url { get; set; } = string.Empty;
    public string? Topic { get; set; }
    public List<string>? Queries { get; set; }
}
