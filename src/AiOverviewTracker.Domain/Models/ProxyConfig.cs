namespace AiOverviewTracker.Domain.Models;

public sealed record ProxyConfig(
    string Server,
    string? Username = null,
    string? Password = null,
    string? Bypass = null);
