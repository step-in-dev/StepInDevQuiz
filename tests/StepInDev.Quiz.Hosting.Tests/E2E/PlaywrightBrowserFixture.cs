using Microsoft.Playwright;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

/// <summary>
/// Owns a dedicated Playwright + Chromium browser instance for a single E2E fixture so
/// fixtures can run in parallel without sharing Playwright's non-thread-safe connection.
/// </summary>
internal sealed class PlaywrightBrowserSession : IAsyncDisposable
{
    private const string ChromiumInstallHint =
        "pwsh bin/Debug/net10.0/playwright.ps1 install chromium";

    private readonly IPlaywright _playwright;

    private PlaywrightBrowserSession(IPlaywright playwright, IBrowser browser)
    {
        _playwright = playwright;
        Browser = browser;
    }

    public IBrowser Browser { get; }

    public static async Task<PlaywrightBrowserSession> LaunchAsync()
    {
        KestrelHostEnvironment.EnsurePlayerDist();
        IPlaywright? playwright = null;
        try
        {
            playwright = await Playwright.CreateAsync();
            var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
            return new PlaywrightBrowserSession(playwright, browser);
        }
        catch (Exception ex)
        {
            playwright?.Dispose();
            Assert.Fail(FormatChromiumLaunchFailure(ex.Message));
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await Browser.DisposeAsync();
        _playwright.Dispose();
    }

    private static string FormatChromiumLaunchFailure(string playwrightMessage)
    {
        var redirected = Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH");
        if (!string.IsNullOrWhiteSpace(redirected))
        {
            return
                $"Playwright failed to launch Chromium while PLAYWRIGHT_BROWSERS_PATH={redirected}. " +
                "Re-run outside the sandbox with PLAYWRIGHT_BROWSERS_PATH unset so Playwright can use the machine cache " +
                "(~/.cache/ms-playwright) instead of re-downloading Chromium. " +
                $"Install Chromium only if it is genuinely missing: `{ChromiumInstallHint}`. " +
                $"({playwrightMessage})";
        }

        return
            "Playwright failed to launch Chromium. A sandbox blocking ~/.cache/ms-playwright or Chromium launch can cause this. " +
            $"Re-run outside the sandbox before installing Chromium with `{ChromiumInstallHint}`. " +
            $"({playwrightMessage})";
    }
}
