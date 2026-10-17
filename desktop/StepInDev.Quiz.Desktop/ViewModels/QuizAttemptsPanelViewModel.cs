using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizAttemptsPanelViewModel : ViewModelBase, IDisposable
{
    private readonly MainViewModel _shell;
    private readonly Func<QuizEditorViewModel?> _selectedEditor;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly object _gate = new();
    private Guid? _quizId;
    private bool _trackingEnabled;
    private int _syncGeneration;
    private bool _disposed;

    public QuizAttemptsPanelViewModel(MainViewModel shell, Func<QuizEditorViewModel?> selectedEditor)
    {
        _shell = shell;
        _selectedEditor = selectedEditor;
        _ = PollLoopAsync(_lifetime.Token);
    }

    public ObservableCollection<QuizAttemptRowViewModel> Attempts { get; } = [];

    public string TabHeader =>
        Attempts.Count > 0 ? $"Результаты ({Attempts.Count})" : "Результаты";

    [ObservableProperty]
    public partial string EmptyMessage { get; set; } = "Выберите тест.";

    [ObservableProperty]
    public partial bool HasAttempts { get; set; }

    /// <summary>
    /// Drop stale rows immediately when the selected quiz changes, then refresh
    /// without waiting for the next poll tick.
    /// </summary>
    public void NotifySelectedEditorChanged()
    {
        var editor = _selectedEditor();
        var quizId = editor?.Id;
        lock (_gate)
        {
            if (quizId != _quizId)
            {
                // Invalidate in-flight syncs before mutating shared state.
                Interlocked.Increment(ref _syncGeneration);
                _quizId = quizId;
                _trackingEnabled = false;
                ClearAttemptsUnlocked(editor is null ? "Выберите тест." : "Пока нет попыток.");
            }
        }

        _ = SyncFromEditorAsync(_lifetime.Token);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _lifetime.Cancel();
        _lifetime.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task PollLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        try
        {
            await SyncFromEditorAsync(cancellationToken);
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await SyncFromEditorAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
    }

    private async Task SyncFromEditorAsync(CancellationToken cancellationToken)
    {
        var generation = Interlocked.Increment(ref _syncGeneration);

        var editor = _selectedEditor();
        var quizId = editor?.Id;
        if (quizId is null || editor is null)
        {
            lock (_gate)
            {
                if (IsStale(generation))
                {
                    return;
                }

                if (_quizId is not null || _trackingEnabled)
                {
                    _quizId = null;
                    _trackingEnabled = false;
                    ClearAttemptsUnlocked("Выберите тест.");
                }
                else
                {
                    EmptyMessage = "Выберите тест.";
                }
            }

            return;
        }

        bool trackingEnabled;
        try
        {
            // Match student host/API: persisted quiz override + global prefs, not the unsaved editor draft.
            var taking = await _shell.UseAttemptServiceAsync(service =>
                service.GetTakingSettings(editor.Code, cancellationToken));
            if (IsStale(generation))
            {
                return;
            }

            trackingEnabled = taking.CollectStudentInfo;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                if (IsStale(generation))
                {
                    return;
                }

                if (_quizId != quizId)
                {
                    // Don't keep showing another quiz's rows while settings are unknown.
                    _quizId = quizId;
                    _trackingEnabled = false;
                    ClearAttemptsUnlocked(FormatLoadError(ex));
                    return;
                }

                trackingEnabled = _trackingEnabled;
            }
        }

        Guid activeQuizId;
        lock (_gate)
        {
            if (IsStale(generation))
            {
                return;
            }

            if (quizId != _quizId || trackingEnabled != _trackingEnabled)
            {
                var quizChanged = quizId != _quizId;
                _quizId = quizId;
                _trackingEnabled = trackingEnabled;
                if (!trackingEnabled)
                {
                    ClearAttemptsUnlocked(
                        "Сбор ФИО и результатов выключен. Включите в «Настройки» или задайте свои настройки у теста.");
                    return;
                }

                // Drop previous quiz rows immediately so a failed refresh cannot leave them visible.
                if (quizChanged)
                {
                    ClearAttemptsUnlocked("Пока нет попыток.");
                }
                else
                {
                    EmptyMessage = "Пока нет попыток.";
                }
            }

            if (_quizId is not Guid id || !_trackingEnabled)
            {
                return;
            }

            activeQuizId = id;
        }

        try
        {
            var summaries = await _shell.UseAttemptServiceAsync(service =>
                service.ListByQuizId(activeQuizId, cancellationToken));
            SyncAttempts(summaries, generation, activeQuizId);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                if (IsStale(generation))
                {
                    return;
                }

                // Keep the last successful list for this quiz if the DB is briefly locked.
                if (!HasAttempts)
                {
                    EmptyMessage = FormatLoadError(ex);
                }
            }
        }
    }

    private bool IsStale(int generation) =>
        generation != _syncGeneration || _lifetime.IsCancellationRequested;

    private void ClearAttemptsUnlocked(string emptyMessage)
    {
        Attempts.Clear();
        HasAttempts = false;
        NotifyTabHeaderChanged();
        EmptyMessage = emptyMessage;
    }

    private void SyncAttempts(
        IReadOnlyList<QuizAttemptSummary> summaries,
        int generation,
        Guid expectedQuizId)
    {
        var rows = summaries
            .OrderByDescending(item => item.OpenedAt)
            .Select(summary => new QuizAttemptRowViewModel(summary))
            .ToList();

        lock (_gate)
        {
            if (IsStale(generation) || _quizId != expectedQuizId)
            {
                return;
            }

            var expanded = Attempts
                .Where(row => row.IsExpanded)
                .Select(row => row.Id)
                .ToHashSet();

            Attempts.Clear();
            foreach (var row in rows)
            {
                if (expanded.Contains(row.Id) && row.HasDetail)
                {
                    row.IsExpanded = true;
                }

                Attempts.Add(row);
            }

            HasAttempts = Attempts.Count > 0;
            NotifyTabHeaderChanged();
            if (!HasAttempts)
            {
                EmptyMessage = "Пока нет попыток.";
            }
        }
    }

    private void NotifyTabHeaderChanged() => OnPropertyChanged(nameof(TabHeader));

    private static string FormatLoadError(Exception ex)
    {
        var detail = string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message.Trim();
        return $"Не удалось загрузить попытки: {detail}";
    }
}
