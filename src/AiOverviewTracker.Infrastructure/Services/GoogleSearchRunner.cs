using System.Text.RegularExpressions;

using AiOverviewTracker.Domain.Enums;
using AiOverviewTracker.Domain.Interfaces;
using AiOverviewTracker.Domain.Models;
using AiOverviewTracker.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using Polly;
using Polly.Timeout;

namespace AiOverviewTracker.Infrastructure.Services;


public sealed class GoogleSearchRunner(
    IAiOverviewDetector detector,
    IBlockDetector blockDetector,
    ICaptchaSolver captchaSolver,
    IOptions<RunnerOptions> options,
    ILogger<GoogleSearchRunner> logger) : IGoogleSearchRunner
{
    private readonly RunnerOptions _options = options.Value;
    
    private static int RandomMs(int min, int max) => Random.Shared.Next(min, max + 1);

    public async Task<SearchResult> RunAsync(string query, string host, RunParams runParams, IProxyProvider proxyProvider, CancellationToken ct)
    {
        var googleUrl = BuildGoogleUrl(query, runParams);
        var timeoutPolicy = Policy.TimeoutAsync(TimeSpan.FromMilliseconds(_options.TimeoutMs), TimeoutStrategy.Optimistic);
        var retryPolicy = Policy.Handle<Exception>().WaitAndRetryAsync(_options.RetryCount, _ => TimeSpan.FromSeconds(1));
        var policy = Policy.WrapAsync(retryPolicy, timeoutPolicy);

        return await policy.ExecuteAsync(async token =>
        {
            using var playwright = await Playwright.CreateAsync();
            var launchOptions = BuildLaunchOptions(proxyProvider.GetProxy());

            await using var browser = await playwright.Chromium.LaunchAsync(launchOptions);
            var context = await browser.NewContextAsync(BuildContextOptions(runParams));
            await context.AddInitScriptAsync("Object.defineProperty(navigator, 'webdriver', { get: () => undefined });");

            var page = await context.NewPageAsync();
            
            try
            {
                await page.GotoAsync($"https://www.google.com/?hl={runParams.Language}&gl={runParams.Geo}", new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.DOMContentLoaded,
                    Timeout = 30_000
                });
            
                try
                {
                    // Иногда кнопка "Принять все" / "I agree" и т.п.
                    var consentButton = page.Locator("button:has-text('Принять все'), button:has-text('I agree'), button:has-text('Accept all')");
                    if (await consentButton.CountAsync() > 0)
                    {
                        await consentButton.First.ClickAsync(new LocatorClickOptions { Timeout = 5_000 });
                        await page.WaitForTimeoutAsync(500);
                    }
                }
                catch
                {
                    // игнорируем — просто продолжаем
                }
            
                var input = page.Locator("textarea[name='q'], input[name='q']").First;

                await input.ClickAsync();
                await page.WaitForTimeoutAsync(RandomMs(120, 380));
            
                // Вводим по символу с небольшими паузами
                foreach (var ch in query)
                {
                    await page.Keyboard.TypeAsync(ch.ToString());
                    await page.WaitForTimeoutAsync(RandomMs(20, 80));
                }

                await page.WaitForTimeoutAsync(RandomMs(200, 600));
                await page.Keyboard.PressAsync("Enter");
            
                // Ждём появления результатов
                await page.WaitForSelectorAsync("#search", new PageWaitForSelectorOptions
                {
                    Timeout = 30_000,
                    State = WaitForSelectorState.Visible
                });
            
                // Доп. пауза как у человека + подгрузка шрифтов/картинок
                await page.WaitForTimeoutAsync(RandomMs(1600, 2000));

                var hasAiBlock = await ExpandAiOverviewAndShowAllSourcesAsync(page);
                var html = await page.ContentAsync();

                if (!hasAiBlock)
                {
                    var block = await blockDetector.DetectAsync(html, token);
                    switch (block.Status)
                    {
                        case CheckStatus.CaptchaRequired:
                            return new SearchResult(DateTime.UtcNow,
                                                    CheckStatus.CaptchaRequired,
                                                    false,
                                                    false,
                                                    block.Message,
                                                    null,
                                                    googleUrl,
                                                    null,
                                                    "captcha");
                        case CheckStatus.Blocked:
                            return new SearchResult(DateTime.UtcNow,
                                                    CheckStatus.Blocked,
                                                    false,
                                                    false,
                                                    block.Message,
                                                    null,
                                                    googleUrl,
                                                    null,
                                                    "blocked");
                        default:
                            return new SearchResult(DateTime.UtcNow,
                                                    CheckStatus.Completed,
                                                    false,
                                                    false,
                                                    null,
                                                    null,
                                                    googleUrl,
                                                    null,
                                                    "not-found");
                    }
                }

                var detect = await detector.DetectAsync(page, host, token);
                byte[]? screenshot = null;
                if (detect is { HasAiBlock: true, HasDomainInAiBlock: true })
                {
                    screenshot = await page.ScreenshotAsync(new PageScreenshotOptions { FullPage = false, Type = ScreenshotType.Jpeg, Quality = 10 });
                }

                return new SearchResult(
                    DateTime.UtcNow,
                    CheckStatus.Completed,
                    detect.HasAiBlock,
                    detect.HasDomainInAiBlock,
                    null,
                    detect.DetectorVersion,
                    googleUrl,
                    screenshot,
                    detect.Details);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Google search failed for query '{Query}'", query);
                return new SearchResult(DateTime.UtcNow, CheckStatus.Error, false, false, ex.Message, null, googleUrl, null, "error");
            }
            finally
            {
                await context.CloseAsync();
                await browser.CloseAsync();
            }
        }, ct);
    }
    
    private static async Task<bool> ExpandAiOverviewAndShowAllSourcesAsync(IPage page)
    {
        await page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);

        // Детектируем наличие AI Overview по заголовку
        var aiHeader = page.Locator("text=/^(Обзор от ИИ|AI Overview)$/i").First;
        if (!await aiHeader.IsVisibleAsync(new() { Timeout = 4000 }))
            return false;

        // Кликаем "Развернуть" (div role=button / aria-label содержит "Развернуть" и "ИИ")
        var expandBtn = page.Locator("div[role='button']")
            .Filter(new LocatorFilterOptions
            {
                Has = page.Locator("[aria-label*='Развернуть']")
            })
            .Filter(new LocatorFilterOptions
            {
                HasTextString = "Развернуть"
            })
            .First;

        // Fallback: иногда aria-label чуть другой или язык EN
        var expandBtnFallback = page.Locator("div[role='button'][aria-label]")
            .Filter(new LocatorFilterOptions
            {
                HasTextRegex = new Regex("^(Развернуть|Expand)$", RegexOptions.IgnoreCase)
            })
            .First;

        if (await expandBtn.IsVisibleAsync(new() { Timeout = 1500 }) || await expandBtnFallback.IsVisibleAsync(new() { Timeout = 1500 }))
        {
            var btn = await expandBtn.IsVisibleAsync() ? expandBtn : expandBtnFallback;
            await btn.ScrollIntoViewIfNeededAsync();
            await btn.ClickAsync(new() { Timeout = 5000 });
        }

        await page.WaitForTimeoutAsync(200);

        // Ищем "Показать все" в источниках
        var showAll = page.Locator("div[role='button'][aria-label]")
            .Filter(new LocatorFilterOptions
            {
                Has = page.Locator("span,div")
                    .Filter(new LocatorFilterOptions { HasTextString = "Показать все" })
            })
            .First;

        var showAllFallback = page.Locator("div[role='button'][aria-label]")
            .Filter(new LocatorFilterOptions
            {
                HasTextRegex = new Regex("^(Показать\\s+все|Show\\s+all)$", RegexOptions.IgnoreCase)
            })
            .First;

        var showAllBtn = (await showAll.IsVisibleAsync(new() { Timeout = 250 }))
            ? showAll
            : (await showAllFallback.IsVisibleAsync(new() { Timeout = 250 }) ? showAllFallback : null);

        if (showAllBtn == null)
        {
            // Прокручиваем вниз — обычно "Показать все" в правом/нижнем блоке источников
            await page.Mouse.WheelAsync(0, 800);
            await page.WaitForTimeoutAsync(120);
            
            showAllBtn = (await showAll.IsVisibleAsync(new() { Timeout = 250 }))
                ? showAll
                : (await showAllFallback.IsVisibleAsync(new() { Timeout = 250 }) ? showAllFallback : null);
        }

        if (showAllBtn != null)
        {
            await showAllBtn.ScrollIntoViewIfNeededAsync();
            // после scrollIntoView элемент может стать перекрыт — небольшой буфер
            await page.WaitForTimeoutAsync(100);
            await showAllBtn.ClickAsync(new() { Timeout = 5000 });
        }
        
        await page.Mouse.WheelAsync(0, -800);
        return true;
    }
    
    private BrowserTypeLaunchOptions BuildLaunchOptions(ProxyConfig? proxy)
    {
        var launchOptions = new BrowserTypeLaunchOptions
        {
            Headless = _options.Headless,
            Args =
            [
                "--disable-blink-features=AutomationControlled",
                "--start-maximized"
            ]
        };

        if (proxy is not null)
        {
            launchOptions.Proxy = new Proxy
            {
                Server = proxy.Server,
                Username = proxy.Username,
                Password = proxy.Password,
                Bypass = proxy.Bypass
            };
        }

        return launchOptions;
    }

    private static BrowserNewContextOptions BuildContextOptions(RunParams runParams)
    {
        var isMobile = runParams.Device.Equals("mobile", StringComparison.OrdinalIgnoreCase);
        var locale = NormalizeLocale(runParams.Language);

        return new BrowserNewContextOptions
        {
            TimezoneId = ResolveBrowserTimezoneId(),
            ViewportSize = isMobile
                ? new ViewportSize
                {
                    Width = 390,
                    Height = 844
                }
                : new ViewportSize
                {
                    Width = 1920,
                    Height = 1080
                },
            DeviceScaleFactor = isMobile ? 3 : 1,
            IsMobile = isMobile,
            HasTouch = isMobile,
            UserAgent = isMobile
                ? "Mozilla/5.0 (Linux; Android 14; Pixel 7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Mobile Safari/537.36"
                : "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36",
            Locale = locale
        };
    }

    private static string ResolveBrowserTimezoneId()
    {
        var timezoneId = TimeZoneInfo.Local.Id;
        if (string.IsNullOrWhiteSpace(timezoneId))
        {
            return "UTC";
        }

        return TimeZoneInfo.TryConvertWindowsIdToIanaId(timezoneId, out var ianaTimezoneId)
            ? ianaTimezoneId
            : timezoneId;
    }

    private static string BuildGoogleUrl(string query, RunParams runParams)
    {
        var parts = new List<string>
        {
            $"q={Uri.EscapeDataString(query)}",
            $"hl={Uri.EscapeDataString(runParams.Language)}",
        };

        if (!string.IsNullOrWhiteSpace(runParams.Geo))
        {
            parts.Add($"gl={Uri.EscapeDataString(runParams.Geo)}");
        }

        return $"https://www.google.com/search?{string.Join("&", parts)}";
    }

    private static string NormalizeLocale(string language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return "ru-RU";
        }

        var trimmed = language.Trim();
        if (trimmed.Equals("ru", StringComparison.OrdinalIgnoreCase))
        {
            return "ru-RU";
        }

        if (trimmed.Equals("en", StringComparison.OrdinalIgnoreCase))
        {
            return "en-US";
        }

        if (!trimmed.Contains('-', StringComparison.Ordinal))
        {
            return trimmed;
        }

        var parts = trimmed.Split('-', 2, StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || string.IsNullOrWhiteSpace(parts[0]) || string.IsNullOrWhiteSpace(parts[1]))
        {
            return trimmed;
        }

        return $"{parts[0].ToLowerInvariant()}-{parts[1].ToUpperInvariant()}";
    }
}
