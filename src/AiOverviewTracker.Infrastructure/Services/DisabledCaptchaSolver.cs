using AiOverviewTracker.Domain.Interfaces;
using AiOverviewTracker.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace AiOverviewTracker.Infrastructure.Services;

public sealed class DisabledCaptchaSolver(IOptions<CaptchaOptions> options) : ICaptchaSolver
{
    public bool IsEnabled => options.Value.Enabled;

    public Task<bool> TrySolveAsync(CancellationToken ct) => Task.FromResult(false);
}
