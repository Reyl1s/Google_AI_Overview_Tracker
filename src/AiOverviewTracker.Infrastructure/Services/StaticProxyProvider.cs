using AiOverviewTracker.Domain.Interfaces;
using AiOverviewTracker.Domain.Models;
using AiOverviewTracker.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace AiOverviewTracker.Infrastructure.Services;

public sealed class StaticProxyProvider(IOptions<ProxyOptions> options) : IProxyProvider
{
    private readonly ProxyOptions _options = options.Value;
    private int _sessionIndex;

    public ProxyConfig? GetProxy()
    {
        if (!_options.Enabled)
        {
            return null;
        }

        return _options.BrightData.Enabled ? BuildBrightDataProxy() : null;
    }

    private ProxyConfig? BuildBrightDataProxy()
    {
        var brightData = _options.BrightData;
        if (string.IsNullOrWhiteSpace(brightData.Username) || string.IsNullOrWhiteSpace(brightData.Password))
        {
            return null;
        }

        var username = brightData.Username.Trim();
        if (!string.IsNullOrWhiteSpace(brightData.Zone) && !username.Contains("-zone-", StringComparison.OrdinalIgnoreCase))
        {
            username = $"{username}-zone-{brightData.Zone.Trim()}";
        }

        if (!string.IsNullOrWhiteSpace(brightData.Country) && !username.Contains("-country-", StringComparison.OrdinalIgnoreCase))
        {
            username = $"{username}-country-{brightData.Country.Trim().ToLowerInvariant()}";
        }

        if (brightData.RotatePerRequest)
        {
            var session = Interlocked.Increment(ref _sessionIndex);
            var prefix = NormalizeSessionPrefix(brightData.SessionPrefix);
            username = $"{username}-session-{prefix}{session}";
        }

        var server = BuildServer(brightData.Server, brightData.Port);
        return new ProxyConfig(server, username, brightData.Password.Trim());
    }

    private static string BuildServer(string hostOrUrl, int port)
    {
        var trimmed = hostOrUrl.Trim();
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            if (uri.IsDefaultPort && port > 0)
            {
                return $"{uri.Scheme}://{uri.Host}:{port}";
            }

            return $"{uri.Scheme}://{uri.Host}:{uri.Port}";
        }

        return port > 0 ? $"http://{trimmed}:{port}" : $"http://{trimmed}";
    }

    private static string NormalizeSessionPrefix(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "aiotracker";
        }

        var filtered = new string(value.Where(char.IsLetterOrDigit).ToArray());
        return string.IsNullOrWhiteSpace(filtered) ? "aiotracker" : filtered.ToLowerInvariant();
    }
}
