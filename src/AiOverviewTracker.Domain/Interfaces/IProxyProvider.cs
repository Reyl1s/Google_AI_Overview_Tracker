using AiOverviewTracker.Domain.Models;

namespace AiOverviewTracker.Domain.Interfaces;

public interface IProxyProvider
{
    ProxyConfig? GetProxy();
}
