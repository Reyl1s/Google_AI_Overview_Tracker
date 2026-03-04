using System.Text.RegularExpressions;
using AiOverviewTracker.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace AiOverviewTracker.Infrastructure.Services;

public sealed class SiteContentExtractor(HttpClient httpClient, ILogger<SiteContentExtractor> logger) : ISiteContentExtractor
{
    public async Task<ExtractedSiteContent> ExtractAsync(string url, CancellationToken ct)
    {
        var html = await TryGetHtmlAsync(url, ct);
        if (string.IsNullOrWhiteSpace(html))
        {
            return new ExtractedSiteContent(null, null, null, null);
        }

        return new ExtractedSiteContent(
            ExtractSingle(html, "<title>(.*?)</title>"),
            ExtractMetaDescription(html),
            ExtractSingle(html, "<h1[^>]*>(.*?)</h1>"),
            ExtractBodySnippet(html));
    }

    private async Task<string?> TryGetHtmlAsync(string url, CancellationToken ct)
    {
        try
        {
            return await httpClient.GetStringAsync(url, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Site content extraction failed for {Url}", url);
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var httpFallback = new UriBuilder(uri) { Scheme = Uri.UriSchemeHttp, Port = -1 }.Uri.ToString();
        try
        {
            logger.LogInformation("Retrying site content extraction over HTTP for {Url}", httpFallback);
            return await httpClient.GetStringAsync(httpFallback, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "HTTP fallback failed for {Url}", httpFallback);
            return null;
        }
    }

    private static string? ExtractMetaDescription(string html)
    {
        var match = Regex.Match(html, "<meta[^>]*name=[\"']description[\"'][^>]*content=[\"'](.*?)[\"'][^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        return match.Success ? Cleanup(match.Groups[1].Value) : null;
    }

    private static string? ExtractSingle(string html, string pattern)
    {
        var match = Regex.Match(html, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
        return match.Success ? Cleanup(match.Groups[1].Value) : null;
    }

    private static string? ExtractBodySnippet(string html)
    {
        var body = Regex.Match(html, "<body[^>]*>(.*?)</body>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        if (!body.Success)
        {
            return null;
        }

        var text = Regex.Replace(body.Groups[1].Value, "<[^>]+>", " ");
        text = Cleanup(text) ?? string.Empty;
        return text.Length <= 400 ? text : text[..400];
    }

    private static string? Cleanup(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return Regex.Replace(text, "\\s+", " ").Trim();
    }
}
