using Microsoft.Playwright;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

[SetUpFixture]
public sealed class PlaywrightBrowserFixture
{
    private const string ChromiumInstallHint =
        "pwsh bin/Debug/net10.0/playwright.ps1 install chromium";

    private static IPlaywright? _playwright;
    private static IBrowser? _browser;

    internal static IBrowser Browser =>
        _browser ?? throw new InvalidOperationException("Playwright browser was not started.");

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        KestrelHostEnvironment.EnsurePlayerDist();
        try
        {
            _playwright = await Playwright.CreateAsync();
            _browser = await _playwright.Chromium.LaunchAsync(new() { Headless = true });
        }
        catch (Exception ex)
        {
            _playwright?.Dispose();
            _playwright = null;
            Assert.Fail(FormatChromiumLaunchFailure(ex.Message));
        }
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

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
            _browser = null;
        }

        _playwright?.Dispose();
        _playwright = null;
    }
}
