using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed class ElapsedClock : ObservableObject, IDisposable
{
    private readonly TimeProvider _timeProvider;
    private ITimer? _timer;
    private SynchronizationContext? _syncContext;
    private long _startedTimestamp;
    private bool _running;
    private string _stoppedText = Format(TimeSpan.Zero);

    public ElapsedClock(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public string Text => _running
        ? Format(_timeProvider.GetElapsedTime(_startedTimestamp))
        : _stoppedText;

    public void Start()
    {
        StopTimer();
        _syncContext = SynchronizationContext.Current;
        _startedTimestamp = _timeProvider.GetTimestamp();
        _running = true;
        OnPropertyChanged(nameof(Text));
        _timer = _timeProvider.CreateTimer(
            OnTick,
            state: null,
            dueTime: TimeSpan.FromSeconds(1),
            period: TimeSpan.FromSeconds(1));
    }

    public void Stop()
    {
        if (_running)
        {
            _stoppedText = Format(_timeProvider.GetElapsedTime(_startedTimestamp));
            _running = false;
        }

        StopTimer();
        OnPropertyChanged(nameof(Text));
    }

    public void Dispose() => Stop();

    private void OnTick(object? _)
    {
        if (!_running)
        {
            return;
        }

        if (_syncContext is null)
        {
            OnPropertyChanged(nameof(Text));
            return;
        }

        _syncContext.Post(_ =>
        {
            if (_running)
            {
                OnPropertyChanged(nameof(Text));
            }
        }, state: null);
    }

    private void StopTimer()
    {
        _timer?.Dispose();
        _timer = null;
    }

    private static string Format(TimeSpan elapsed)
    {
        var totalSeconds = Math.Max(0, (int)elapsed.TotalSeconds);
        var minutes = totalSeconds / 60;
        var seconds = totalSeconds % 60;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{minutes}:{seconds:D2}");
    }
}
