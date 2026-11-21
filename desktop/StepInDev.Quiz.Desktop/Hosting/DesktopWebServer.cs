using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Hosting;

namespace StepInDev.Quiz.Desktop.Hosting;

public sealed class DesktopWebServer : IAsyncDisposable
{
    private readonly string[] _args;
    private readonly object _gate = new();
    private WebApplication? _host;
    private TaskCompletionSource? _startGate;
    private bool _starting;
    private bool _stopRequested;

    public DesktopWebServer(string[] args)
    {
        _args = args;
    }

    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _host is not null || _starting;
            }
        }
    }

    public async Task StartAsync(int port, CancellationToken cancellationToken = default)
    {
        if (port is < UiPreferences.MinPort or > UiPreferences.MaxPort)
        {
            throw new ArgumentOutOfRangeException(nameof(port));
        }

        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            if (_host is not null || _starting)
            {
                throw new InvalidOperationException("Локальный сервер уже запущен.");
            }

            _starting = true;
            _stopRequested = false;
            _startGate = startGate;
        }

        WebApplication? host = null;
        var aborted = false;
        try
        {
            host = QuizWebHost.Create(
                _args,
                QuizHostKind.Desktop,
                builder => builder.Logging.SetMinimumLevel(LogLevel.Warning),
                listenPort: port);
            await host.StartAsync(cancellationToken).ConfigureAwait(false);

            lock (_gate)
            {
                _starting = false;
                if (_stopRequested)
                {
                    _stopRequested = false;
                    aborted = true;
                }
                else
                {
                    _host = host;
                    host = null;
                }

                _startGate = null;
            }
        }
        catch
        {
            lock (_gate)
            {
                _starting = false;
                _stopRequested = false;
                _startGate = null;
            }

            throw;
        }
        finally
        {
            startGate.TrySetResult();
            if (host is not null)
            {
                await DisposeHostAsync(host).ConfigureAwait(false);
            }
        }

        if (aborted)
        {
            throw new OperationCanceledException();
        }
    }

    public async Task StopAsync()
    {
        Task? inFlight;
        WebApplication? host;
        lock (_gate)
        {
            if (_starting)
            {
                _stopRequested = true;
            }

            inFlight = _startGate?.Task;
            host = _host;
            _host = null;
        }

        if (inFlight is not null)
        {
            // Wait until Create/Start finishes and tears down if stop was requested,
            // so Program exit does not dispose core DI under an in-flight host build.
            await inFlight.ConfigureAwait(false);
            return;
        }

        if (host is null)
        {
            return;
        }

        await DisposeHostAsync(host).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync() => new(StopAsync());

    private static Task DisposeHostAsync(WebApplication host)
    {
        // The desktop lifetime leaves Avalonia's synchronization context on this
        // thread. Blocking on shutdown here deadlocks: Kestrel posts its stop
        // continuation back to that context, and the context can only run on
        // this thread.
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
