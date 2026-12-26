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
    private static readonly TimeSpan ResolvedTtl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan MissTtl = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(2);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ReverseDnsLookup _lookup;
    private readonly TimeProvider _timeProvider;
    private readonly Channel<ResolveRequest> _channel;
    private readonly ConcurrentDictionary<string, CacheEntry> _ipCache = new(StringComparer.Ordinal);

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

    public void Enqueue(Guid attemptId, string? ipAddress, bool bypassMissCache = false) =>
        EnqueueCore(AttemptKind.Quiz, attemptId, ipAddress, bypassMissCache);

    public void EnqueueTyping(Guid attemptId, string? ipAddress, bool bypassMissCache = false) =>
        EnqueueCore(AttemptKind.Typing, attemptId, ipAddress, bypassMissCache);

    private void EnqueueCore(AttemptKind kind, Guid attemptId, string? ipAddress, bool bypassMissCache)
    {
        if (attemptId == Guid.Empty || string.IsNullOrWhiteSpace(ipAddress))
        {
            return;
        }

        _channel.Writer.TryWrite(new ResolveRequest(kind, attemptId, ipAddress.Trim(), bypassMissCache));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Parallel.ForEachAsync(
                _channel.Reader.ReadAllAsync(stoppingToken),
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = WorkerCount,
                    CancellationToken = stoppingToken
                },
                ProcessSafeAsync).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host shutdown cancels the queue reader.
        }
    }

    private async ValueTask ProcessSafeAsync(ResolveRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await ProcessAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Host shutdown cancels in-flight lookups.
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private async Task ProcessAsync(ResolveRequest request, CancellationToken cancellationToken)
    {
        var hostName = await ResolveIpAsync(request.IpAddress, request.BypassMissCache, cancellationToken)
            .ConfigureAwait(false);
        if (hostName is null)
        {
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        if (request.Kind == AttemptKind.Typing)
        {
            var typingRepo = scope.ServiceProvider.GetRequiredService<ITypingAttemptRepository>();
            await typingRepo.TryUpdateClientHostName(
                request.AttemptId,
                request.IpAddress,
                hostName,
                cancellationToken).ConfigureAwait(false);
            return;
        }

        var repository = scope.ServiceProvider.GetRequiredService<IQuizAttemptRepository>();
        await repository.TryUpdateClientHostName(
            request.AttemptId,
            request.IpAddress,
            hostName,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<string?> ResolveIpAsync(
        string ipAddress,
        bool bypassMissCache,
        CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        if (TryReadCache(ipAddress, bypassMissCache, now, out var cached))
        {
            return cached;
        }

        string? hostName = null;
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(LookupTimeout);
            var raw = await _lookup(ipAddress, timeoutCts.Token).ConfigureAwait(false);
            hostName = NormalizeHostName(raw, ipAddress);
        }
        catch (Exception ex) when (IsLookupFailure(ex, cancellationToken))
        {
            hostName = null;
        }

        RememberCache(ipAddress, hostName, now);
        return hostName;
    }

    private bool TryReadCache(
        string ipAddress,
        bool bypassMissCache,
        DateTimeOffset now,
        out string? hostName)
    {
        hostName = null;
        if (!_ipCache.TryGetValue(ipAddress, out var cached) || cached.ExpiresAt <= now)
        {
            return false;
        }

        if (bypassMissCache && cached.HostName is null)
        {
            return false;
        }

        hostName = cached.HostName;
        return true;
    }

    private static bool IsLookupFailure(Exception ex, CancellationToken cancellationToken) =>
        ex is SocketException
        || ex is ArgumentException
        || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    private void RememberCache(string ipAddress, string? hostName, DateTimeOffset now)
    {
        if (_ipCache.Count >= IpCacheLimit)
        {
            _ipCache.Clear();
        }

        var ttl = hostName is null ? MissTtl : ResolvedTtl;
        _ipCache[ipAddress] = new CacheEntry(hostName, now + ttl);
    }

    private enum AttemptKind
    {
        Quiz,
        Typing
    }

    private readonly record struct ResolveRequest(AttemptKind Kind, Guid AttemptId, string IpAddress, bool BypassMissCache);

    private readonly record struct CacheEntry(string? HostName, DateTimeOffset ExpiresAt);
}
