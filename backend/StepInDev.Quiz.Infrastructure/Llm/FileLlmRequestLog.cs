using System.Text;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Infrastructure.Llm;

public sealed partial class FileLlmRequestLog : ILlmRequestLog
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly byte[] SessionSeparatorBytes = Utf8NoBom.GetBytes("\n\n---\n\n");

    private readonly object _gate = new();
    private readonly string _path;
    private readonly List<SessionState> _activeSessions = [];
    private SessionState? _legacySession;
    private bool _initialized;
    private bool _hasFrozenSessions;
    private bool _tailDirty;
    private long _frozenLength;

    public FileLlmRequestLog(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
    }

    public string FilePath => _path;

    internal int ActiveSessionCount
    {
        get
        {
            lock (_gate)
            {
                return _activeSessions.Count;
            }
        }
    }

    internal long FrozenByteCount
    {
        get
        {
            lock (_gate)
            {
                return _frozenLength;
            }
        }
    }

    public void BeginSession(string model, string baseUrl, IReadOnlyList<string> toolNames)
    {
        var session = CreateSession(model, baseUrl, toolNames, label: null);
        lock (_gate)
        {
            if (_legacySession is not null)
            {
                _legacySession.Complete();
                if (_tailDirty)
                {
                    FlushAndFreezeUnlocked();
                }
                else
                {
                    FreezeCompletedPrefixUnlocked();
                }
            }

            _legacySession = session;
            try
            {
                AttachAndFlushUnlocked(session);
            }
            catch
            {
                if (ReferenceEquals(_legacySession, session))
                {
                    _legacySession = null;
                }

                throw;
            }
        }
    }

    public ILlmRequestLogSession StartSession(
        string model,
        string baseUrl,
        IReadOnlyList<string> toolNames,
        string? label = null)
    {
        var session = CreateSession(model, baseUrl, toolNames, label);
        lock (_gate)
        {
            AttachAndFlushUnlocked(session);
        }

        return session;
    }

    public void RecordTurn(
        int turn,
        bool jsonObject,
        bool toolsEnabled,
        IReadOnlyList<LlmRequestLogMessage> messages,
        string? response = null,
        LlmTurnUsage? usage = null,
        LlmReasoningEffort? reasoningEffort = null)
    {
        SessionState? latest;
        lock (_gate)
        {
            latest = _activeSessions.Count == 0 ? null : _activeSessions[^1];
        }

        latest?.RecordTurn(turn, jsonObject, toolsEnabled, messages, response, usage, reasoningEffort);
    }

    private void RecordTurn(SessionState session, TurnSnapshot snapshot)
    {
        lock (_gate)
        {
            if (session.IsCompleted)
            {
                return;
            }

            if (snapshot.Usage is not null)
            {
                session.TurnUsages[snapshot.Turn] = snapshot.Usage;
            }

            session.LatestTurn = snapshot;
            session.RefreshRenderedBytes();
            _tailDirty = true;
            FlushAndFreezeUnlocked();
        }
    }

    private void CompleteSession(SessionState session)
    {
        lock (_gate)
        {
            if (session.IsCompleted)
            {
                return;
            }

            session.Complete();
            if (_tailDirty)
            {
                try
                {
                    FlushAndFreezeUnlocked();
                }
                catch (Exception)
                {
                    // Keep _tailDirty so the next successful write can retry.
                }
            }
            else
            {
                FreezeCompletedPrefixUnlocked();
            }
        }
    }

    private void AttachAndFlushUnlocked(SessionState session)
    {
        var wasDirty = _tailDirty;
        _activeSessions.Add(session);
        try
        {
            FlushAndFreezeUnlocked();
        }
        catch (Exception)
        {
            _activeSessions.Remove(session);
            if ((wasDirty || _tailDirty) && (_initialized || _activeSessions.Count > 0))
            {
                try
                {
                    FlushAndFreezeUnlocked();
                }
                catch (Exception)
                {
                    // Keep _tailDirty so the next successful write can retry.
                }
            }

            throw;
        }
    }

    private void FlushAndFreezeUnlocked()
    {
        FlushTailUnlocked();
        FreezeCompletedPrefixUnlocked();
    }

    private void FreezeCompletedPrefixUnlocked()
    {
        if (_tailDirty)
        {
            return;
        }

        var evicted = 0;
        while (evicted < _activeSessions.Count && _activeSessions[evicted].IsCompleted)
        {
            var completed = _activeSessions[evicted];
            if (_hasFrozenSessions)
            {
                _frozenLength += SessionSeparatorBytes.Length;
            }

            _frozenLength += completed.RenderedBytes.Length;
            _hasFrozenSessions = true;
            if (ReferenceEquals(_legacySession, completed))
            {
                _legacySession = null;
            }

            evicted++;
        }

        if (evicted > 0)
        {
            _activeSessions.RemoveRange(0, evicted);
        }
    }

    private void FlushTailUnlocked()
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var mode = _initialized ? FileMode.OpenOrCreate : FileMode.Create;
        using var stream = new FileStream(_path, mode, FileAccess.Write, FileShare.Read);
        _tailDirty = true;
        if (_initialized && stream.Length < _frozenLength)
        {
            _frozenLength = 0;
            _hasFrozenSessions = false;
        }

        stream.Seek(_frozenLength, SeekOrigin.Begin);
        for (var index = 0; index < _activeSessions.Count; index++)
        {
            if (_hasFrozenSessions || index > 0)
            {
                stream.Write(SessionSeparatorBytes);
            }

            stream.Write(_activeSessions[index].RenderedBytes);
        }

        stream.SetLength(stream.Position);
        _initialized = true;
        _tailDirty = false;
    }

    private SessionState CreateSession(
        string model,
        string baseUrl,
        IReadOnlyList<string> toolNames,
        string? label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(baseUrl);
        ArgumentNullException.ThrowIfNull(toolNames);
        return new SessionState(this, BuildHeader(model, baseUrl, toolNames, label));
    }

    private static string BuildHeader(
        string model,
        string baseUrl,
        IReadOnlyList<string> toolNames,
        string? label)
    {
        var tools = toolNames.Count == 0
            ? "(none)"
            : string.Join(", ", toolNames);
        var labelBlock = string.IsNullOrWhiteSpace(label)
            ? string.Empty
            : $"\nLabel: {label.Trim()}";

        return $"""
            LLM request log
            The API key is not written to this file.

            Started: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}
            Model: {model}
            URL: {baseUrl}
            Tools: {tools}{labelBlock}

            """;
    }
}
