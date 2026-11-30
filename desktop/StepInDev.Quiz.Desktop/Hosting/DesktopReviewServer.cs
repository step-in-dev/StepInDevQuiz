using System.Buffers.Text;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging;
using StepInDev.Quiz.Hosting;

namespace StepInDev.Quiz.Desktop.Hosting;

public sealed class DesktopReviewServer : IAsyncDisposable
{
    private readonly string[] _args;
    private readonly object _gate = new();
    private readonly Func<Task>? _startCoreOverride;
    private readonly Func<string, WebApplication>? _createHost;
    private WebApplication? _host;
    private string? _listenUrl;
    private string? _token;
    private Task? _startTask;
    private bool _disposed;

    public DesktopReviewServer(string[] args)
        : this(args, startCoreOverride: null, createHost: null)
    {
    }

    internal DesktopReviewServer(
        string[] args,
        Func<Task>? startCoreOverride,
        Func<string, WebApplication>? createHost = null)
    {
        _args = args;
        _startCoreOverride = startCoreOverride;
        _createHost = createHost;
    }

    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _host is not null;
            }
        }
    }

    public Task EnsureStartedAsync(CancellationToken cancellationToken = default)
    {
        Task start;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_startTask is null || _startTask.IsFaulted || _startTask.IsCanceled)
            {
                _startTask = StartCoreAsync();
            }

            start = _startTask;
        }

        return start.WaitAsync(cancellationToken);
    }

    public string BuildReviewUrl(Guid quizId, Guid? initialQuestionId = null, bool hardestFirst = false)
    {
        string listenUrl;
        string token;
        lock (_gate)
        {
            if (_host is null || _listenUrl is null || _token is null)
            {
                throw new InvalidOperationException("Сервер разбора ещё не запущен.");
            }

            listenUrl = _listenUrl;
            token = _token;
        }

        var url = $"{listenUrl}/review/{quizId:D}?token={Uri.EscapeDataString(token)}";
        if (initialQuestionId is Guid questionId && questionId != Guid.Empty)
        {
            url += $"&question={questionId:D}";
        }

        if (hardestFirst)
        {
            url += "&sort=hardest";
        }

        return url;
    }

    public async ValueTask DisposeAsync()
    {
        Task? start;
        WebApplication? host;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            start = _startTask;
            host = _host;
            _host = null;
            _listenUrl = null;
            _token = null;
        }

        if (start is not null)
        {
            try
            {
                await start.ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // Startup failed or was cancelled; nothing left to stop.
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }

        lock (_gate)
        {
            host ??= _host;
            _host = null;
        }

        if (host is not null)
        {
            await DisposeHostAsync(host).ConfigureAwait(false);
        }
    }

    private Task StartCoreAsync() =>
        _startCoreOverride is not null ? _startCoreOverride() : StartHostAsync();

    private async Task StartHostAsync()
    {
        var token = CreateAccessToken();
        WebApplication? host = _createHost is not null
            ? _createHost(token)
            : ReviewWebHost.Create(
                _args,
                token,
                builder => builder.Logging.SetMinimumLevel(LogLevel.Warning));
        try
        {
            await host.StartAsync().ConfigureAwait(false);

            var addresses = QuizWebHost.GetListenAddresses(host);
            var listenUrl = addresses
                .Select(NormalizeListenUrl)
                .FirstOrDefault(url => url is not null);
            if (listenUrl is null)
            {
                throw new InvalidOperationException("Не удалось определить адрес сервера разбора.");
            }

            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _host = host;
                _token = token;
                _listenUrl = listenUrl;
                host = null;
            }
        }
        finally
        {
            if (host is not null)
            {
                await DisposeHostAsync(host).ConfigureAwait(false);
            }
        }
    }

    private static string CreateAccessToken()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Base64Url.EncodeToString(bytes);
    }

    private static string? NormalizeListenUrl(string address)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (uri.Host is "0.0.0.0" or "[::]" or "::")
        {
            var builder = new UriBuilder(uri) { Host = "127.0.0.1" };
            return builder.Uri.GetLeftPart(UriPartial.Authority);
        }

        return uri.GetLeftPart(UriPartial.Authority);
    }

    private static Task DisposeHostAsync(WebApplication host)
    {
        return Task.Run(async () =>
        {
            try
            {
                await host.StopAsync().ConfigureAwait(false);
            }
            finally
            {
                await host.DisposeAsync().ConfigureAwait(false);
            }
        });
    }
}
