using Microsoft.Playwright;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

[TestFixture]
public sealed class PlaywrightPageDiagnosticsTests
{
    private PlaywrightBrowserSession _browser = null!;
    private IBrowserContext _context = null!;
    private IPage _page = null!;
    private PlaywrightPageDiagnostics? _diagnostics;

    [OneTimeSetUp]
    public async Task OneTimeSetUp() => _browser = await PlaywrightBrowserSession.LaunchAsync();

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }
    }

    [SetUp]
    public async Task SetUp()
    {
        _context = await _browser.Browser.NewContextAsync();
        _page = await _context.NewPageAsync();
        _diagnostics = PlaywrightPageDiagnostics.Attach(_page);
    }

    [TearDown]
    public async Task TearDown()
    {
        _diagnostics?.WriteIfTestFailed();
        _diagnostics?.Dispose();
        _diagnostics = null;

        if (_context is not null)
        {
            await _context.DisposeAsync();
        }
    }

    [Test]
    public async Task BuildReport_CapturesPageConsoleRequestAndHttpErrors()
    {
        await RouteAndLoadAsync();
        await TriggerPageEventsAsync();

        var report = await WaitForReportAsync(ReportHasExpectedEvents);

        Assert.That(report, Does.Contain("--- Playwright diagnostics (BuildReport_CapturesPageConsoleRequestAndHttpErrors) ---"));
        Assert.That(report, Does.Contain("URL: https://diagnostics.test/"));
        Assert.That(report, Does.Contain("pageerror:"));
        Assert.That(report, Does.Contain("page boom"));
        Assert.That(report, Does.Contain("console.error: console marker"));
        Assert.That(report, Does.Not.Contain("log marker"));
        Assert.That(report, Does.Contain("requestfailed: GET /abortme"));
        Assert.That(report, Does.Contain("-> GET /fail500"));
        Assert.That(report, Does.Contain("-> GET /"));
        Assert.That(report, Does.Contain("HTTP >= 400 responses:"));
        // The 500 response appears once in the HTTP-errors section and once in
        // the timeline, proving error responses survive timeline eviction.
        Assert.That(CountOccurrences(report, "<- 500 GET /fail500"), Is.EqualTo(2));
    }

    [Test]
    public async Task Dispose_DetachesListenersSoLaterEventsAreNotRecorded()
    {
        await RouteAndLoadAsync();
        await _page.EvaluateAsync<bool>("() => { console.error('before dispose'); return true; }");
        await WaitForReportAsync(text => text.Contains("before dispose", StringComparison.Ordinal));

        _diagnostics!.Dispose();
        await _page.EvaluateAsync<bool>(
            """
            () => {
              console.error('after dispose');
              setTimeout(() => { throw new Error('after dispose boom'); }, 0);
              return true;
            }
            """);

        // Flush macrotasks in the browser and allow any (wrongly) recorded event to arrive.
        await _page.EvaluateAsync("() => new Promise(resolve => setTimeout(resolve, 20))");
        await Task.Delay(50);

        var report = _diagnostics.BuildReport();
        Assert.That(report, Does.Contain("before dispose"));
        Assert.That(report, Does.Not.Contain("after dispose"));
    }

    private async Task RouteAndLoadAsync()
    {
        await _page.RouteAsync(
            "**/*",
            async route =>
            {
                if (route.Request.Url.Contains("/abortme", StringComparison.Ordinal))
                {
                    await route.AbortAsync("failed");
                }
                else if (route.Request.Url.Contains("/fail500", StringComparison.Ordinal))
                {
                    await route.FulfillAsync(new RouteFulfillOptions
                    {
                        Status = 500,
                        Body = "boom",
                        ContentType = "text/plain"
                    });
                }
                else
                {
                    await route.FulfillAsync(new RouteFulfillOptions
                    {
                        Status = 200,
                        Body = "<html><body>diagnostics</body></html>",
                        ContentType = "text/html"
                    });
                }
            });
        await _page.GotoAsync("https://diagnostics.test/");
    }

    private async Task TriggerPageEventsAsync()
    {
        await _page.EvaluateAsync<bool>(
            """
            async () => {
              console.log('log marker');
              console.error('console marker');
              setTimeout(() => { throw new Error('page boom'); }, 0);
              await fetch('/fail500').catch(() => {});
              await fetch('/abortme').catch(() => {});
              await new Promise(resolve => setTimeout(resolve, 50));
              return true;
            }
            """);
    }

    private async Task<string> WaitForReportAsync(Func<string, bool> predicate)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(5);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var report = _diagnostics!.BuildReport();
            if (predicate(report))
            {
                return report;
            }

            await Task.Delay(15);
        }

        var finalReport = _diagnostics!.BuildReport();
        Assert.Fail($"Diagnostics did not capture expected events within 5 seconds:\n{finalReport}");
        return finalReport;
    }

    private static bool ReportHasExpectedEvents(string text)
    {
        if (!text.Contains("page boom", StringComparison.Ordinal))
        {
            return false;
        }

        if (!text.Contains("console marker", StringComparison.Ordinal))
        {
            return false;
        }

        if (!text.Contains("requestfailed:", StringComparison.Ordinal))
        {
            return false;
        }

        if (!text.Contains("/abortme", StringComparison.Ordinal))
        {
            return false;
        }

        return text.Contains("<- 500 GET /fail500", StringComparison.Ordinal);
    }

    private static int CountOccurrences(string text, string fragment)
    {
        var count = 0;
        var index = 0;
        while (true)
        {
            index = text.IndexOf(fragment, index, StringComparison.Ordinal);
            if (index < 0)
            {
                return count;
            }

            count++;
            index += fragment.Length;
        }
    }
}
