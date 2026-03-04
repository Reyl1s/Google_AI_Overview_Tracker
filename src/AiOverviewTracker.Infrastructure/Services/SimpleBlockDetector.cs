using AiOverviewTracker.Domain.Enums;
using AiOverviewTracker.Domain.Interfaces;
using AiOverviewTracker.Domain.Models;

namespace AiOverviewTracker.Infrastructure.Services;

public sealed class SimpleBlockDetector : IBlockDetector
{
    private static readonly string[] CaptchaMarkers = ["recaptcha", "i'm not a robot", "solve the captcha", "captcha"];
    private static readonly string[] BlockMarkers = ["unusual traffic", "access denied", "temporarily blocked", "detected unusual"];

    public Task<BlockDetectResult> DetectAsync(string html, CancellationToken ct)
    {
        var low = html.ToLowerInvariant();
        if (CaptchaMarkers.Any(low.Contains))
        {
            return Task.FromResult(new BlockDetectResult(CheckStatus.CaptchaRequired, "Captcha page detected."));
        }

        if (BlockMarkers.Any(low.Contains))
        {
            return Task.FromResult(new BlockDetectResult(CheckStatus.Blocked, "Google block page detected."));
        }

        return Task.FromResult(new BlockDetectResult(null, null));
    }
}
