using System.Text.RegularExpressions;
using AiOverviewTracker.Domain.Interfaces;
using AiOverviewTracker.Domain.Models;
using AiOverviewTracker.Infrastructure.Options;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace AiOverviewTracker.Infrastructure.Services;

public sealed class AiOverviewDetector(IOptions<DetectionRulesOptions> options) : IAiOverviewDetector
{
    private readonly DetectionRulesOptions _rules = options.Value;

    public async Task<AiDetectResult> DetectAsync(IPage page, string host, CancellationToken ct)
    {
        var targetHost = NormalizeHost(host);
        var aiHeader = page.Locator("text=/^(Обзор от ИИ|AI Overview)$/i").First;
        if (!await aiHeader.IsVisibleAsync(new() { Timeout = 4000 }))
            return new AiDetectResult(false, false, _rules.DetectorVersion, "not-found");
        
        var rhs = page.Locator("[data-xid='aim-aside-initial-corroboration-container']").First;

        if (await rhs.CountAsync() == 0)
            return new AiDetectResult(true, true, _rules.DetectorVersion, "AI sources container not found");
        
        var links = rhs.Locator("a[href]");
        
        // var hrefs = await links.EvaluateAllAsync<string[]>("els => els.map(a => a.getAttribute('href') || '').filter(h => h.length > 0)");

        var hrefs = new List<string>();
        
        var dialog = await FindVisibleDialogAsync(page);
        if (dialog != null)
        {
            foreach (var h in await ExtractHrefsFromUlAsync(dialog))
                hrefs.Add(h);
        }
        
        foreach (var href in hrefs.Distinct())
        {
            var realUrl = UnwrapGoogleHref(href);
            if (string.IsNullOrWhiteSpace(realUrl))
                continue;

            realUrl = UnwrapTranslateGoogle(realUrl) ?? realUrl;
            if (!TryGetHostFromUrl(realUrl!, out var aiBlockHost))
                continue;
        
            var normHost = NormalizeHost(aiBlockHost);
            
            if (HostMatches(normHost, targetHost))
                return new AiDetectResult(true, true, _rules.DetectorVersion, "found");
        }
        
        return new AiDetectResult(true, false, _rules.DetectorVersion, "Target host not found in AI sources");
    }
    
    private static async Task<string[]> ExtractHrefsFromUlAsync(ILocator scope)
    {
        // Берём все UL и из каждого — все a[href]
        return await scope.Locator("ul").Locator("a[href]")
                          .EvaluateAllAsync<string[]>(
                                                      "els => els.map(a => a.getAttribute('href') || '').filter(Boolean)"
                                                     );
    }
    
    private static async Task<ILocator?> FindVisibleDialogAsync(IPage page)
    {
        var dialogs = page.Locator("[role='dialog']");
        var count = await dialogs.CountAsync();
        for (int i = 0; i < count; i++)
        {
            var d = dialogs.Nth(i);
            if (await d.IsVisibleAsync()) return d;
        }
        return null;
    }
    
    private static string? UnwrapGoogleHref(string href)
    {
        if (string.IsNullOrWhiteSpace(href)) return null;

        if (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            href.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return href;

        if (href.StartsWith("/url?", StringComparison.OrdinalIgnoreCase))
        {
            var m = Regex.Match(href, @"[?&]q=([^&]+)", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            var decoded = Uri.UnescapeDataString(m.Groups[1].Value);
            return (decoded.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    decoded.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                ? decoded
                : null;
        }

        if (href.StartsWith("//")) return "https:" + href;
        return null;
    }

    private static string? UnwrapTranslateGoogle(string url)
    {
        try
        {
            var uri = new Uri(url);
            if (!uri.Host.Equals("translate.google.com", StringComparison.OrdinalIgnoreCase))
                return null;

            var q = System.Web.HttpUtility.ParseQueryString(uri.Query);
            var u = q.Get("u");
            if (string.IsNullOrWhiteSpace(u)) return null;

            var decoded = Uri.UnescapeDataString(u);
            if (decoded.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                decoded.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return decoded;

            return null;
        }
        catch { return null; }
    }
    
    private static bool TryGetHostFromUrl(string url, out string host)
    {
        host = "";
        try
        {
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                // если выглядит как домен.tld/...
                if (Regex.IsMatch(url, @"^[a-z0-9\-\.]+\.[a-z]{2,}(/|$)", RegexOptions.IgnoreCase))
                    url = "https://" + url;
                else
                    return false;
            }

            var uri = new Uri(url);
            host = uri.Host;
            return !string.IsNullOrWhiteSpace(host);
        }
        catch
        {
            return false;
        }
    }
    
    private static string NormalizeHost(string hostOrUrl)
    {
        if (TryGetHostFromUrl(hostOrUrl, out var hostFromUrl))
            hostOrUrl = hostFromUrl;

        var h = hostOrUrl.Trim().ToLowerInvariant();

        if (h.StartsWith("www."))
            h = h[4..];

        h = h.TrimEnd('.');

        return h;
    }

    private static bool HostMatches(string sourceHost, string targetHost)
    {
        return sourceHost == targetHost || sourceHost.EndsWith("." + targetHost, StringComparison.Ordinal);
    }
}
