using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Hosting;

public delegate Task<string?> ReverseDnsLookup(string ipAddress, CancellationToken cancellationToken);

public sealed class ClientHostNameResolver : BackgroundService
{
    private const int QueueCapacity = 256;
    private const int WorkerCount = 4;
    private const int IpCacheLimit = 512;
    private const int PersistedLimit = 1024;
    private static readonly TimeSpan ResolvedTtl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan MissTtl = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan MissRetryDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(2);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ReverseDnsLookup _lookup;
    private readonly TimeProvider _timeProvider;
    private readonly Channel<ResolveRequest> _channel;
    private readonly ConcurrentDictionary<string, CacheEntry> _ipCache = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<Guid, string> _persistedAttempts = [];
    private readonly ConcurrentDictionary<Guid, string> _retriedAttempts = [];
    private CancellationToken _stoppingToken;

    public ClientHostNameResolver(
        IServiceScopeFactory scopeFactory,
        ReverseDnsLookup lookup,
        TimeProvider timeProvider)
    {
        _scopeFactory = scopeFactory;
        _lookup = lookup;
        _timeProvider = timeProvider;
        _channel = Channel.CreateBounded<ResolveRequest>(new BoundedChannelOptions(QueueCapacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = false
        });
    }

    public static async Task<string?> DefaultLookupAsync(
        string ipAddress,
        CancellationToken cancellationToken)
    {
        var entry = await Dns.GetHostEntryAsync(ipAddress, cancellationToken).ConfigureAwait(false);
        return entry.HostName;
    }

    public static string? NormalizeHostName(string? rawHostName, string ipAddress)
    {
        var trimmed = (rawHostName ?? string.Empty).Trim().TrimEnd('.');
        if (trimmed.Length == 0
            || trimmed.Length > QuizAttemptLimits.ClientHostNameMaxLength
            || string.Equals(trimmed, ipAddress, StringComparison.OrdinalIgnoreCase)
            || IPAddress.TryParse(trimmed, out _))
        {
            return null;
        }

        return trimmed;
    }

    public void Enqueue(Guid attemptId, string? ipAddress, bool force = false)
    {
        if (attemptId == Guid.Empty || string.IsNullOrWhiteSpace(ipAddress))
        {
            return;
        }

        var ip = ipAddress.Trim();
        if (!force
            && _persistedAttempts.TryGetValue(attemptId, out var lastIp)
            && string.Equals(lastIp, ip, StringComparison.Ordinal))
        {
            return;
        }

        _channel.Writer.TryWrite(new ResolveRequest(attemptId, ip, force));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _stoppingToken = stoppingToken;
        var workers = new Task[WorkerCount];
        for (var i = 0; i < WorkerCount; i++)
        {
            workers[i] = RunWorkerAsync(stoppingToken);
        }

        await Task.WhenAll(workers).ConfigureAwait(false);
    }

    private async Task RunWorkerAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var request in _channel.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
            {
                try
                {
                    await ProcessAsync(request, stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host shutdown cancels the queue reader.
        }
    }

    private async Task ProcessAsync(ResolveRequest request, CancellationToken stoppingToken)
    {
        var hostName = await ResolveIpAsync(request.IpAddress, request.Force, stoppingToken)
            .ConfigureAwait(false);
        if (hostName is null)
        {
            ScheduleMissRetry(request);
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IQuizAttemptRepository>();
        await repository.TryUpdateClientHostName(
            request.AttemptId,
            request.IpAddress,
            hostName,
            stoppingToken).ConfigureAwait(false);
        RememberPersisted(request.AttemptId, request.IpAddress);
    }

    private async Task<string?> ResolveIpAsync(
        string ipAddress,
        bool force,
        CancellationToken stoppingToken)
    {
        var now = _timeProvider.GetUtcNow();
        if (TryReadCache(ipAddress, force, now, out var cached))
        {
            return cached;
        }

        string? hostName = null;
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            timeoutCts.CancelAfter(LookupTimeout);
            var raw = await _lookup(ipAddress, timeoutCts.Token).ConfigureAwait(false);
            hostName = NormalizeHostName(raw, ipAddress);
        }
        catch (Exception ex) when (IsLookupFailure(ex, stoppingToken))
        {
            hostName = null;
        }

        RememberCache(ipAddress, hostName, now);
        return hostName;
    }

    private bool TryReadCache(string ipAddress, bool force, DateTimeOffset now, out string? hostName)
    {
        hostName = null;
        if (!_ipCache.TryGetValue(ipAddress, out var cached) || cached.ExpiresAt <= now)
        {
            return false;
        }

        if (force && cached.HostName is null)
        {
            return false;
        }

        hostName = cached.HostName;
        return true;
    }

    private static bool IsLookupFailure(Exception ex, CancellationToken stoppingToken) =>
        ex is SocketException
        || ex is ArgumentException
        || (ex is OperationCanceledException && !stoppingToken.IsCancellationRequested);

    private void ScheduleMissRetry(ResolveRequest request)
    {
        if (IsPersisted(request.AttemptId, request.IpAddress))
        {
            return;
        }

        if (_retriedAttempts.TryGetValue(request.AttemptId, out var retriedIp)
            && string.Equals(retriedIp, request.IpAddress, StringComparison.Ordinal))
        {
            return;
        }

        RememberRetried(request.AttemptId, request.IpAddress);
        _ = RetryMissAsync(request);
    }

    private async Task RetryMissAsync(ResolveRequest request)
    {
        try
        {
            await Task.Delay(MissRetryDelay, _timeProvider, _stoppingToken).ConfigureAwait(false);
            Enqueue(request.AttemptId, request.IpAddress, force: true);
        }
        catch (OperationCanceledException) when (_stoppingToken.IsCancellationRequested)
        {
            // Host shutdown cancels the delayed miss retry.
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private bool IsPersisted(Guid attemptId, string ipAddress) =>
        _persistedAttempts.TryGetValue(attemptId, out var lastIp)
        && string.Equals(lastIp, ipAddress, StringComparison.Ordinal);

    private void RememberCache(string ipAddress, string? hostName, DateTimeOffset now)
    {
        if (_ipCache.Count >= IpCacheLimit)
        {
            _ipCache.Clear();
        }

        var ttl = hostName is null ? MissTtl : ResolvedTtl;
        _ipCache[ipAddress] = new CacheEntry(hostName, now + ttl);
    }

    private void RememberPersisted(Guid attemptId, string ipAddress)
    {
        if (_persistedAttempts.Count >= PersistedLimit)
        {
            _persistedAttempts.Clear();
        }

        _persistedAttempts[attemptId] = ipAddress;
    }

    private void RememberRetried(Guid attemptId, string ipAddress)
    {
        if (_retriedAttempts.Count >= PersistedLimit)
        {
            _retriedAttempts.Clear();
        }

        _retriedAttempts[attemptId] = ipAddress;
    }

    private readonly record struct ResolveRequest(Guid AttemptId, string IpAddress, bool Force);

    private readonly record struct CacheEntry(string? HostName, DateTimeOffset ExpiresAt);
}
