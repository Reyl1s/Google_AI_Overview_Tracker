namespace AiOverviewTracker.Application.Contracts;

public sealed class RunRequestDto
{
    public RunParamsDto? RunParams { get; set; }
    public List<SiteInputDto> Sites { get; set; } = new();
}

public sealed class RunParamsDto
{
    public string? Geo { get; set; }
    public string? Language { get; set; }
    public string? Device { get; set; }
}

public sealed class SiteInputDto
{
    public string Url { get; set; } = string.Empty;
    public string? Topic { get; set; }
    public List<string>? Queries { get; set; }
}
