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
            Assert.Fail($"{ChromiumInstallHint} ({ex.Message})");
        }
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
