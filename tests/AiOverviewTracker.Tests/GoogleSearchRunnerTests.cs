using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using AiOverviewTracker.Domain.Enums;
using AiOverviewTracker.Domain.Models;
using AiOverviewTracker.Infrastructure.Options;
using AiOverviewTracker.Infrastructure.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AiOverviewTracker.Tests;

public sealed class GoogleSearchRunnerTests
{
    [Fact]
    public async Task RunAsync_ParsesBrightDataEnvelope_AndExtractsRequestId()
    {
        const string apiKey = "test-api-key";
        const string zone = "test-zone";
        Environment.SetEnvironmentVariable("BRIGHTDATA_API_KEY", apiKey);
        Environment.SetEnvironmentVariable("BRIGHTDATA_ZONE", zone);

        try
        {
            var handler = new StubHttpMessageHandler(_ =>
            {
                var envelope =
                    """
                    {
                      "status_code": 200,
                      "body": "{\"input\":{\"request_id\":\"req_123\"},\"ai_overview\":{\"texts\":[{\"type\":\"paragraph\",\"snippet\":\"test\"}],\"references\":[{\"href\":\"https://example.com/article\"}]}}"
                    }
                    """;

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(envelope, Encoding.UTF8, "application/json")
                });
            });

            var httpClient = new HttpClient(handler);
            var options = Options.Create(new BrightDataOptions
            {
                ApiUrl = "https://api.brightdata.com/request",
                Format = "json",
                DataFormat = "parsed",
                GoogleSearchBaseUrl = "https://www.google.com/search",
                RequestTimeoutSeconds = 30
            });

            var runner = new GoogleSearchRunner(httpClient, options, NullLogger<GoogleSearchRunner>.Instance);

            var result = await runner.RunAsync(
                "test query",
                "example.com",
                new RunParams("RU", "ru", "desktop"),
                CancellationToken.None);

            result.Status.Should().Be(CheckStatus.Completed);
            result.HasAiBlock.Should().BeTrue();
            result.HasDomainInAiBlock.Should().BeTrue();
            result.RequestId.Should().Be("req_123");
            result.Details.Should().Be("found");
        }
        finally
        {
            Environment.SetEnvironmentVariable("BRIGHTDATA_API_KEY", null);
            Environment.SetEnvironmentVariable("BRIGHTDATA_ZONE", null);
        }
    }

    [Fact]
    public async Task RunAsync_SetsDesktopMobileFlag_ToZero_WhenDeviceIsDesktopOrNull()
    {
        const string apiKey = "test-api-key";
        const string zone = "test-zone";
        Environment.SetEnvironmentVariable("BRIGHTDATA_API_KEY", apiKey);
        Environment.SetEnvironmentVariable("BRIGHTDATA_ZONE", zone);

        try
        {
            var sentUrls = new List<string>();
            var handler = new StubHttpMessageHandler(async request =>
            {
                sentUrls.Add(await ExtractRequestedUrlAsync(request));

                var envelope =
                    """
                    {
                      "status_code": 200,
                      "body": "{\"input\":{\"request_id\":\"req_123\"},\"ai_overview\":{\"texts\":[{\"type\":\"paragraph\",\"snippet\":\"test\"}],\"references\":[{\"href\":\"https://example.com/article\"}]}}"
                    }
                    """;

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(envelope, Encoding.UTF8, "application/json")
                };
            });

            var httpClient = new HttpClient(handler);
            var options = Options.Create(new BrightDataOptions
            {
                ApiUrl = "https://api.brightdata.com/request",
                Format = "json",
                DataFormat = "parsed",
                GoogleSearchBaseUrl = "https://www.google.com/search",
                RequestTimeoutSeconds = 30
            });

            var runner = new GoogleSearchRunner(httpClient, options, NullLogger<GoogleSearchRunner>.Instance);

            await runner.RunAsync("desktop query", "example.com", new RunParams("RU", "ru", "desktop"), CancellationToken.None);
            await runner.RunAsync("null query", "example.com", new RunParams("RU", "ru", null), CancellationToken.None);

            sentUrls.Should().HaveCount(2);
            sentUrls[0].Should().Contain("brd_mobile=0");
            sentUrls[1].Should().Contain("brd_mobile=0");
        }
        finally
        {
            Environment.SetEnvironmentVariable("BRIGHTDATA_API_KEY", null);
            Environment.SetEnvironmentVariable("BRIGHTDATA_ZONE", null);
        }
    }

    [Fact]
    public async Task RunAsync_SetsMobileFlag_ToOne_WhenDeviceIsMobile()
    {
        const string apiKey = "test-api-key";
        const string zone = "test-zone";
        Environment.SetEnvironmentVariable("BRIGHTDATA_API_KEY", apiKey);
        Environment.SetEnvironmentVariable("BRIGHTDATA_ZONE", zone);

        try
        {
            string? sentUrl = null;
            var handler = new StubHttpMessageHandler(async request =>
            {
                sentUrl = await ExtractRequestedUrlAsync(request);

                var envelope =
                    """
                    {
                      "status_code": 200,
                      "body": "{\"input\":{\"request_id\":\"req_123\"},\"ai_overview\":{\"texts\":[{\"type\":\"paragraph\",\"snippet\":\"test\"}],\"references\":[{\"href\":\"https://example.com/article\"}]}}"
                    }
                    """;

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(envelope, Encoding.UTF8, "application/json")
                };
            });

            var httpClient = new HttpClient(handler);
            var options = Options.Create(new BrightDataOptions
            {
                ApiUrl = "https://api.brightdata.com/request",
                Format = "json",
                DataFormat = "parsed",
                GoogleSearchBaseUrl = "https://www.google.com/search",
                RequestTimeoutSeconds = 30
            });

            var runner = new GoogleSearchRunner(httpClient, options, NullLogger<GoogleSearchRunner>.Instance);

            await runner.RunAsync("mobile query", "example.com", new RunParams("RU", "ru", "mobile"), CancellationToken.None);

            sentUrl.Should().NotBeNull();
            sentUrl.Should().Contain("brd_mobile=1");
        }
        finally
        {
            Environment.SetEnvironmentVariable("BRIGHTDATA_API_KEY", null);
            Environment.SetEnvironmentVariable("BRIGHTDATA_ZONE", null);
        }
    }

    [Fact]
    public async Task RunAsync_FallsBackToDefaultGeoAndLanguage_WhenValuesAreEmpty()
    {
        const string apiKey = "test-api-key";
        const string zone = "test-zone";
        Environment.SetEnvironmentVariable("BRIGHTDATA_API_KEY", apiKey);
        Environment.SetEnvironmentVariable("BRIGHTDATA_ZONE", zone);

        try
        {
            string? sentUrl = null;
            var handler = new StubHttpMessageHandler(async request =>
            {
                sentUrl = await ExtractRequestedUrlAsync(request);

                var envelope =
                    """
                    {
                      "status_code": 200,
                      "body": "{\"input\":{\"request_id\":\"req_123\"},\"ai_overview\":{\"texts\":[{\"type\":\"paragraph\",\"snippet\":\"test\"}],\"references\":[{\"href\":\"https://example.com/article\"}]}}"
                    }
                    """;

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(envelope, Encoding.UTF8, "application/json")
                };
            });

            var httpClient = new HttpClient(handler);
            var options = Options.Create(new BrightDataOptions
            {
                ApiUrl = "https://api.brightdata.com/request",
                Format = "json",
                DataFormat = "parsed",
                GoogleSearchBaseUrl = "https://www.google.com/search",
                RequestTimeoutSeconds = 30
            });

            var runner = new GoogleSearchRunner(httpClient, options, NullLogger<GoogleSearchRunner>.Instance);

            await runner.RunAsync("empty locale query", "example.com", new RunParams("", "   ", "desktop"), CancellationToken.None);

            sentUrl.Should().NotBeNull();
            sentUrl.Should().Contain("gl=RU");
            sentUrl.Should().Contain("hl=ru");
        }
        finally
        {
            Environment.SetEnvironmentVariable("BRIGHTDATA_API_KEY", null);
            Environment.SetEnvironmentVariable("BRIGHTDATA_ZONE", null);
        }
    }

    [Fact]
    public async Task RunAsync_RetriesOnPayloadErrors_AndSucceeds()
    {
        const string apiKey = "test-api-key";
        const string zone = "test-zone";
        Environment.SetEnvironmentVariable("BRIGHTDATA_API_KEY", apiKey);
        Environment.SetEnvironmentVariable("BRIGHTDATA_ZONE", zone);

        try
        {
            var attempt = 0;
            var delays = new List<TimeSpan>();
            var handler = new StubHttpMessageHandler(_ =>
            {
                attempt++;

                var payload = attempt switch
                {
                    1 => """
                         {
                           "status_code": 502,
                           "headers": {
                             "x-brd-error": "waiting for selector \"#main\" failed: timeout 30000ms exceeded",
                             "x-brd-error-code": "expect_element"
                           },
                           "body": ""
                         }
                         """,
                    2 => """
                         {
                           "status_code": 502,
                           "headers": {
                             "x-brd-error": "waiting for selector \"#main\" failed: timeout 30000ms exceeded",
                             "x-brd-error-code": "expect_element"
                           },
                           "body": ""
                         }
                         """,
                    _ => """
                         {
                           "status_code": 200,
                           "body": "{\"input\":{\"request_id\":\"req_789\"},\"ai_overview\":{\"texts\":[{\"type\":\"paragraph\",\"snippet\":\"test\"}],\"references\":[{\"href\":\"https://example.com/article\"}]}}"
                         }
                         """
                };

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json")
                });
            });

            var httpClient = new HttpClient(handler);
            var options = Options.Create(new BrightDataOptions
            {
                ApiUrl = "https://api.brightdata.com/request",
                Format = "json",
                DataFormat = "parsed",
                GoogleSearchBaseUrl = "https://www.google.com/search",
                RequestTimeoutSeconds = 30
            });

            var runner = new GoogleSearchRunner(
                httpClient,
                options,
                NullLogger<GoogleSearchRunner>.Instance,
                (delay, _) =>
                {
                    delays.Add(delay);
                    return Task.CompletedTask;
                });

            var result = await runner.RunAsync(
                "test query",
                "example.com",
                new RunParams("RU", "ru", "desktop"),
                CancellationToken.None);

            result.Status.Should().Be(CheckStatus.Completed);
            result.RequestId.Should().Be("req_789");
            attempt.Should().Be(3);
            delays.Should().ContainInOrder(TimeSpan.FromSeconds(5));
        }
        finally
        {
            Environment.SetEnvironmentVariable("BRIGHTDATA_API_KEY", null);
            Environment.SetEnvironmentVariable("BRIGHTDATA_ZONE", null);
        }
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return handler(request);
        }
    }

    private static async Task<string> ExtractRequestedUrlAsync(HttpRequestMessage request)
    {
        var payload = await request.Content!.ReadAsStringAsync();
        using var document = JsonDocument.Parse(payload);
        return document.RootElement.GetProperty("url").GetString()!;
    }
}
