using System.Diagnostics;
using System.Text;
using Microsoft.Playwright;
using NUnit.Framework.Interfaces;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

/// <summary>
/// Collects page errors, console errors, failed requests, HTTP errors and a
/// bounded request/response timeline from a Playwright page. The collector is
/// silent while a test runs and dumps a compact report to
/// <see cref="TestContext.Out" /> only when the test fails, so a green run
/// produces no extra output but a timeout keeps the browser/network context
/// that caused it.
/// </summary>
internal sealed class PlaywrightPageDiagnostics : IDisposable
{
    private const int MaxTimelineEntries = 50;

    private readonly IPage _page;
    private readonly object _gate = new();
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
    private readonly List<string> _pageErrors = [];
    private readonly List<string> _consoleErrors = [];
    private readonly List<string> _failedRequests = [];
    private readonly List<string> _httpErrorResponses = [];
    private readonly List<string> _timeline = [];
    private bool _detached;

    private PlaywrightPageDiagnostics(IPage page)
    {
        _page = page;
        _page.PageError += OnPageError;
        _page.Console += OnConsole;
        _page.RequestFailed += OnRequestFailed;
        _page.Request += OnRequest;
        _page.Response += OnResponse;
    }

    public static PlaywrightPageDiagnostics Attach(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return new PlaywrightPageDiagnostics(page);
    }

    public void WriteIfTestFailed()
    {
        var context = TestContext.CurrentContext;
        if (context is null || context.Result.Outcome.Status != TestStatus.Failed)
        {
            return;
        }

        Detach();
        TestContext.Out.WriteLine(BuildReport());
    }

    public string BuildReport()
    {
        string[] pageErrors;
        string[] consoleErrors;
        string[] failedRequests;
        string[] httpErrorResponses;
        string[] timeline;
        lock (_gate)
        {
            pageErrors = _pageErrors.ToArray();
            consoleErrors = _consoleErrors.ToArray();
            failedRequests = _failedRequests.ToArray();
            httpErrorResponses = _httpErrorResponses.ToArray();
            timeline = _timeline.ToArray();
        }

        var builder = new StringBuilder();
        builder.Append("--- Playwright diagnostics (");
        builder.Append(CurrentTestName());
        builder.AppendLine(") ---");
        builder.Append("URL: ");
        builder.AppendLine(CurrentPageUrl());
        AppendSection(builder, "Page errors", pageErrors);
        AppendSection(builder, "Console errors", consoleErrors);
        AppendSection(builder, "Failed requests", failedRequests);
        AppendSection(builder, "HTTP >= 400 responses", httpErrorResponses);
        AppendSection(builder, "Recent requests/responses", timeline);
        return builder.ToString().TrimEnd();
    }

    public void Dispose() => Detach();

    private void Detach()
    {
        lock (_gate)
        {
            if (_detached)
            {
                return;
            }

            _detached = true;
        }

        _page.PageError -= OnPageError;
        _page.Console -= OnConsole;
        _page.RequestFailed -= OnRequestFailed;
        _page.Request -= OnRequest;
        _page.Response -= OnResponse;
    }

    private static string CurrentTestName()
    {
        var test = TestContext.CurrentContext?.Test;
        return test?.Name ?? "unknown test";
    }

    private string CurrentPageUrl() => _page.IsClosed ? "(closed)" : _page.Url;

    private static void AppendSection(StringBuilder builder, string title, string[] entries)
    {
        if (entries.Length == 0)
        {
            builder.Append(title);
            builder.AppendLine(": (none)");
            return;
        }

        builder.Append(title);
        builder.AppendLine(":");
        foreach (var entry in entries)
        {
            builder.Append("  ");
            builder.AppendLine(entry);
        }
    }

    private static string FormatPath(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            return uri.PathAndQuery;
        }

        return url;
    }

    private void AddTimelineLocked(string entry)
    {
        _timeline.Add(entry);
        while (_timeline.Count > MaxTimelineEntries)
        {
            _timeline.RemoveAt(0);
        }
    }

    private void OnPageError(object? sender, string message)
    {
        lock (_gate)
        {
            if (_detached)
            {
                return;
            }

            _pageErrors.Add($"+{_stopwatch.ElapsedMilliseconds}ms pageerror: {message}");
        }
    }

    private void OnConsole(object? sender, IConsoleMessage message)
    {
        if (message.Type != "error")
        {
            return;
        }

        lock (_gate)
        {
            if (_detached)
            {
                return;
            }

            _consoleErrors.Add($"+{_stopwatch.ElapsedMilliseconds}ms console.error: {message.Text}");
        }
    }

    private void OnRequest(object? sender, IRequest request)
    {
        var entry = $"+{_stopwatch.ElapsedMilliseconds}ms -> {request.Method} {FormatPath(request.Url)}";
        lock (_gate)
        {
            if (_detached)
            {
                return;
            }

            AddTimelineLocked(entry);
        }
    }

    private void OnResponse(object? sender, IResponse response)
    {
        var entry =
            $"+{_stopwatch.ElapsedMilliseconds}ms <- {response.Status} {response.Request.Method} {FormatPath(response.Url)}";
        lock (_gate)
        {
            if (_detached)
            {
                return;
            }

            AddTimelineLocked(entry);
            if (response.Status >= 400)
            {
                _httpErrorResponses.Add(entry);
            }
        }
    }

    private void OnRequestFailed(object? sender, IRequest request)
    {
        var failure = request.Failure ?? "(unknown failure)";
        var entry =
            $"+{_stopwatch.ElapsedMilliseconds}ms requestfailed: {request.Method} {FormatPath(request.Url)} — {failure}";
        lock (_gate)
        {
            if (_detached)
            {
                return;
            }

            _failedRequests.Add(entry);
        }
    }
}
