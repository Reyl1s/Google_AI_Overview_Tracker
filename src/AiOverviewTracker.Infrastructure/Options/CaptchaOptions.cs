namespace AiOverviewTracker.Infrastructure.Options;

public sealed class CaptchaOptions
{
    public const string SectionName = "Captcha";
    public bool Enabled { get; set; }
    public string Provider { get; set; } = "disabled";
    public string? ApiKey { get; set; }
}
