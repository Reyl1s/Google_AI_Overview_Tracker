namespace AiOverviewTracker.Infrastructure.Options;

public sealed class ProxyOptions
{
    public const string SectionName = "Proxy";
    public bool Enabled { get; set; }
    public BrightDataProxyOptions BrightData { get; set; } = new();
}

public sealed class BrightDataProxyOptions
{
    public bool Enabled { get; set; }
    public string Server { get; set; } = "brd.superproxy.io";
    public int Port { get; set; } = 33335;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Zone { get; set; } = string.Empty;
    public string? Country { get; set; }
    public bool RotatePerRequest { get; set; } = true;
    public string SessionPrefix { get; set; } = "aiotracker";
}
