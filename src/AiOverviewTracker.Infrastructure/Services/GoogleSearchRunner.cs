using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using AiOverviewTracker.Domain.Enums;
using AiOverviewTracker.Domain.Interfaces;
using AiOverviewTracker.Domain.Models;
using AiOverviewTracker.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AiOverviewTracker.Infrastructure.Services;

public sealed class GoogleSearchRunner(
    HttpClient httpClient,
    IOptions<BrightDataOptions> options,
    ILogger<GoogleSearchRunner> logger,
    Func<TimeSpan, CancellationToken, Task>? delay = null) : IGoogleSearchRunner
{
    private const string ApiKeyEnvironmentVariableName = "BRIGHTDATA_API_KEY";
    private const string ZoneEnvironmentVariableName = "BRIGHTDATA_ZONE";
    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.Zero,
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(10)
    ];
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly BrightDataOptions _options = options.Value;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? Task.Delay;

    public async Task<SearchResult> RunAsync(string query, string host, RunParams runParams, CancellationToken ct)
    {
        var googleUrl = BuildGoogleUrl(query, runParams);
        var apiKey = Environment.GetEnvironmentVariable(ApiKeyEnvironmentVariableName)?.Trim();
        var zone = Environment.GetEnvironmentVariable(ZoneEnvironmentVariableName)?.Trim();

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new SearchResult(
                DateTime.UtcNow,
                CheckStatus.Error,
                false,
                false,
                null,
                $"Bright Data API key is not configured. Set environment variable {ApiKeyEnvironmentVariableName}.",
                googleUrl,
                null,
                "brightdata-api-key-missing");
        }

        if (string.IsNullOrWhiteSpace(zone))
        {
            return new SearchResult(
                DateTime.UtcNow,
                CheckStatus.Error,
                false,
                false,
                null,
                $"Bright Data zone is not configured. Set environment variable {ZoneEnvironmentVariableName}.",
                googleUrl,
                null,
                "brightdata-zone-missing");
        }

        try
        {
            for (var attempt = 0; ; attempt++)
            {
                using var request = BuildRequest(googleUrl, apiKey, zone);
                using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
                var payload = await response.Content.ReadAsStringAsync(ct);

                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning(
                        "Bright Data request failed with status {StatusCode} for query '{Query}'. Payload: {Payload}",
                        (int)response.StatusCode,
                        query,
                        payload);

                    return new SearchResult(
                        DateTime.UtcNow,
                        CheckStatus.Error,
                        false,
                        false,
                        null,
                        $"Bright Data request failed with status {(int)response.StatusCode}.",
                        googleUrl,
                        null,
                        "brightdata-http-error");
                }

                using var document = JsonDocument.Parse(payload);

                if (TryGetPayloadError(document.RootElement, out var payloadError))
                {
                    if (attempt < RetryDelays.Length)
                    {
                        var retryDelay = RetryDelays[attempt];
                        logger.LogWarning(
                            "Bright Data payload error for query '{Query}' on attempt {Attempt}. Retrying in {DelaySeconds}s. Error: {Error}",
                            query,
                            attempt + 1,
                            retryDelay.TotalSeconds,
                            payloadError);

                        if (retryDelay > TimeSpan.Zero)
                        {
                            await _delay(retryDelay, ct);
                        }

                        continue;
                    }

                    logger.LogWarning(
                        "Bright Data payload error persisted after retries for query '{Query}'. Payload: {Payload}",
                        query,
                        payload);

                    return new SearchResult(
                        DateTime.UtcNow,
                        CheckStatus.Error,
                        false,
                        false,
                        null,
                        payloadError,
                        googleUrl,
                        null,
                        "brightdata-payload-error");
                }

                var parseResult = TryExtractSerpPayload(document.RootElement, out var serpRoot, out var parseError);
                if (!parseResult)
                {
                    logger.LogWarning(
                        "Bright Data response parsing failed for query '{Query}'. Payload: {Payload}",
                        query,
                        payload);

                    return new SearchResult(
                        DateTime.UtcNow,
                        CheckStatus.Error,
                        false,
                        false,
                        null,
                        parseError,
                        googleUrl,
                        null,
                        "brightdata-parse-error");
                }

                var analysis = AnalyzeResponse(serpRoot, host);
                var requestId = ExtractRequestId(serpRoot);

                return new SearchResult(
                    DateTime.UtcNow,
                    CheckStatus.Completed,
                    analysis.HasAiOverview,
                    analysis.HasTargetHost,
                    requestId,
                    null,
                    googleUrl,
                    null,
                    analysis.Details);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new SearchResult(
                DateTime.UtcNow,
                CheckStatus.Error,
                false,
                false,
                null,
                "Bright Data request timed out.",
                googleUrl,
                null,
                "brightdata-timeout");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Bright Data search failed for query '{Query}'", query);
            return new SearchResult(
                DateTime.UtcNow,
                CheckStatus.Error,
                false,
                false,
                null,
                ex.Message,
                googleUrl,
                null,
                "brightdata-error");
        }
    }

    private HttpRequestMessage BuildRequest(string url, string apiKey, string zone)
    {
        var body = new BrightDataRequest(
            zone,
            url,
            _options.Format,
            _options.DataFormat);

        var json = JsonSerializer.Serialize(body, JsonOptions);
        var request = new HttpRequestMessage(HttpMethod.Post, _options.ApiUrl)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return request;
    }

    private static bool TryExtractSerpPayload(JsonElement root, out JsonElement serpRoot, out string? error)
    {
        serpRoot = default;
        error = null;

        if (root.TryGetProperty("body", out var bodyElement) && bodyElement.ValueKind == JsonValueKind.String)
        {
            var body = bodyElement.GetString();
            if (string.IsNullOrWhiteSpace(body))
            {
                error = "Bright Data response body is empty.";
                return false;
            }

            try
            {
                var innerDocument = JsonDocument.Parse(body);
                serpRoot = innerDocument.RootElement.Clone();
                innerDocument.Dispose();
                return true;
            }
            catch (JsonException)
            {
                error = "Bright Data response body is not valid JSON.";
                return false;
            }
        }

        if (root.TryGetProperty("ai_overview", out _))
        {
            serpRoot = root;
            return true;
        }

        error = "Bright Data response does not contain a parsable SERP payload.";
        return false;
    }

    private static bool TryGetPayloadError(JsonElement root, out string? error)
    {
        error = null;

        if (!root.TryGetProperty("status_code", out var statusCodeElement) || statusCodeElement.ValueKind != JsonValueKind.Number)
        {
            return false;
        }

        var statusCode = statusCodeElement.GetInt32();
        string? brdError = null;
        string? brdErrorCode = null;

        if (root.TryGetProperty("headers", out var headers) && headers.ValueKind == JsonValueKind.Object)
        {
            if (headers.TryGetProperty("x-brd-error", out var errorElement) && errorElement.ValueKind == JsonValueKind.String)
            {
                brdError = errorElement.GetString();
            }

            if (headers.TryGetProperty("x-brd-error-code", out var errorCodeElement) && errorCodeElement.ValueKind == JsonValueKind.String)
            {
                brdErrorCode = errorCodeElement.GetString();
            }
        }

        if (statusCode >= 400)
        {
            error = !string.IsNullOrWhiteSpace(brdError)
                ? $"Bright Data payload error {statusCode}: {brdError}"
                : $"Bright Data payload error {statusCode}.";
            return true;
        }

        if (!string.IsNullOrWhiteSpace(brdError))
        {
            error = !string.IsNullOrWhiteSpace(brdErrorCode)
                ? $"Bright Data payload error {brdErrorCode}: {brdError}"
                : $"Bright Data payload error: {brdError}";
            return true;
        }

        return false;
    }

    private static string? ExtractRequestId(JsonElement root)
    {
        if (!root.TryGetProperty("input", out var input) || input.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!input.TryGetProperty("request_id", out var requestIdElement) || requestIdElement.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return requestIdElement.GetString();
    }

    private AnalysisResult AnalyzeResponse(JsonElement root, string host)
    {
        if (!root.TryGetProperty("ai_overview", out var aiOverview) || aiOverview.ValueKind != JsonValueKind.Object)
        {
            return new AnalysisResult(false, false, "not-found");
        }

        var hasTexts = aiOverview.TryGetProperty("texts", out var texts)
            && texts.ValueKind == JsonValueKind.Array
            && texts.GetArrayLength() > 0;

        var references = ExtractReferenceHosts(aiOverview);
        var targetHost = NormalizeHost(host);
        var hasTargetHost = references.Any(sourceHost => HostMatches(sourceHost, targetHost));

        return new AnalysisResult(
            hasTexts || references.Count > 0,
            hasTargetHost,
            hasTargetHost ? "found" : "target-host-not-found");
    }

    private static HashSet<string> ExtractReferenceHosts(JsonElement aiOverview)
    {
        var hosts = new HashSet<string>(StringComparer.Ordinal);

        if (!aiOverview.TryGetProperty("references", out var references) || references.ValueKind != JsonValueKind.Array)
        {
            return hosts;
        }

        foreach (var reference in references.EnumerateArray())
        {
            if (!reference.TryGetProperty("href", out var hrefElement) || hrefElement.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var href = hrefElement.GetString();
            if (string.IsNullOrWhiteSpace(href))
            {
                continue;
            }

            if (!Uri.TryCreate(href, UriKind.Absolute, out var uri))
            {
                continue;
            }

            hosts.Add(NormalizeHost(uri.Host));
        }

        return hosts;
    }

    private string BuildGoogleUrl(string query, RunParams runParams)
    {
        var isMobile = string.Equals(runParams.Device, "mobile", StringComparison.OrdinalIgnoreCase);
        var geo = string.IsNullOrWhiteSpace(runParams.Geo) ? "RU" : runParams.Geo;
        var language = string.IsNullOrWhiteSpace(runParams.Language) ? "ru" : runParams.Language;

        var parts = new List<string>
        {
            $"q={Uri.EscapeDataString(query)}",
            "brd_json=1",
            "brd_ai_overview=2",
            $"brd_mobile={(isMobile ? "1" : "0")}",
            $"gl={Uri.EscapeDataString(geo)}",
            $"hl={Uri.EscapeDataString(language)}"
        };

        return $"{_options.GoogleSearchBaseUrl}?{string.Join("&", parts)}";
    }

    private static string NormalizeHost(string hostOrUrl)
    {
        var value = hostOrUrl.Trim().ToLowerInvariant();
        if (value.StartsWith("www.", StringComparison.Ordinal))
        {
            value = value[4..];
        }

        return value.TrimEnd('.');
    }

    private static bool HostMatches(string sourceHost, string targetHost)
    {
        return sourceHost == targetHost || sourceHost.EndsWith("." + targetHost, StringComparison.Ordinal);
    }

    private sealed record BrightDataRequest(
        string Zone,
        string Url,
        string Format,
        [property: JsonPropertyName("data_format")] string DataFormat);

    private sealed record AnalysisResult(
        bool HasAiOverview,
        bool HasTargetHost,
        string Details);
}
