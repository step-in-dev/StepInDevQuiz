using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizAttemptsPanelViewModel : ViewModelBase, IDisposable
{
    internal const string CollectionDisabledEmptyMessage =
        "В режиме «Практика» результаты не собираются.";

    private readonly MainViewModel _shell;
    private readonly Func<QuizEditorViewModel?> _selectedEditor;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly object _gate = new();
    private readonly DebounceGate _nameColumnWidthSave = new();
    private Guid? _quizId;
    private bool _trackingEnabled;
    private int _syncGeneration;
    private bool _suppressNameColumnWidthSave;
    private bool _disposed;

    public QuizAttemptsPanelViewModel(MainViewModel shell, Func<QuizEditorViewModel?> selectedEditor)
    {
        _shell = shell;
        _selectedEditor = selectedEditor;
        _ = LoadNameColumnWidthAsync();
        _ = PollLoopAsync(_lifetime.Token);
    }

    [ObservableProperty]
    public partial double NameColumnWidth { get; set; } = UiPreferences.DefaultAttemptsNameColumnWidth;

    /// <summary>
    /// Test seam for confirmation dialogs (defaults to <see cref="MainViewModel.ConfirmAsync"/>).
    /// </summary>
    internal Func<string, string, Task<bool>> ConfirmAsync { get; set; } = MainViewModel.ConfirmAsync;

    public ObservableCollection<QuizAttemptRowViewModel> Attempts { get; } = [];

    /// <summary>
    /// Incremented after each successful <see cref="SyncAttempts"/> pass (including no-op reuse).
    /// </summary>
    internal int AttemptSyncCount { get; private set; }

    public string TabHeader =>
        Attempts.Count > 0 ? $"Результаты ({Attempts.Count})" : "Результаты";

    public bool ShowMarkColumn
    {
        get
        {
            var editor = _selectedEditor();
            if (editor is null || editor.Mode != Domain.Quizzes.QuizMode.Control)
            {
                return false;
            }

            return ResolveSelectedMarkScale() is not null;
        }
    }

    private MarkScaleContent? ResolveSelectedMarkScale()
    {
        var editor = _selectedEditor();
        if (editor?.MarkScaleId is not Guid scaleId)
        {
            return null;
        }

        return _shell.MarkScales.FirstOrDefault(scale => scale.Id == scaleId);
    }

    /// <summary>
    /// Re-evaluate mark column visibility and row mark text after quiz or library scale changes.
    /// </summary>
    public void NotifyMarkScaleChanged()
    {
        OnPropertyChanged(nameof(ShowMarkColumn));
        foreach (var row in Attempts)
        {
            row.NotifyMarkScaleChanged();
        }
    }

    [ObservableProperty]
    public partial string EmptyMessage { get; set; } = "Выберите тест.";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ClearAttemptsCommand))]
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
                // Keep the current empty text until sync knows tracking; do not claim "no attempts".
                ClearAttemptsUnlocked(editor is null ? "Выберите тест." : EmptyMessage);
            }
        }

        NotifyMarkScaleChanged();
        _ = SyncFromEditorAsync(_lifetime.Token);
    }

    /// <summary>
    /// Re-read taking settings and attempts for the current quiz without waiting for the poll tick.
    /// </summary>
    public void RefreshNow() => _ = SyncFromEditorAsync(_lifetime.Token);

    [RelayCommand]
    private async Task DeleteAttemptAsync(QuizAttemptRowViewModel? row)
    {
        if (row is null || _disposed)
        {
            return;
        }

        var confirmed = await ConfirmAsync(
            "Удалить результат",
            $"Удалить результат «{row.FullName}»?");
        if (!confirmed || _disposed)
        {
            return;
        }

        try
        {
            await _shell.UseAttemptServiceAsync(service =>
                service.DeleteAttempt(row.Id, _lifetime.Token));
            await SyncFromEditorAsync(_lifetime.Token);
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                if (!_disposed)
                {
                    EmptyMessage = FormatLoadError(ex);
                }
            }
        }
    }

    [RelayCommand(CanExecute = nameof(CanClearAttempts))]
    private async Task ClearAttemptsAsync()
    {
        Guid quizId;
        int count;
        lock (_gate)
        {
            if (_disposed || !_quizId.HasValue || Attempts.Count == 0)
            {
                return;
            }

            quizId = _quizId.Value;
            count = Attempts.Count;
        }

        var confirmed = await ConfirmAsync(
            "Очистить результаты",
            $"Удалить все результаты по этому тесту ({count})?");
        if (!confirmed || _disposed)
        {
            return;
        }

        try
        {
            await _shell.UseAttemptServiceAsync(service =>
                service.DeleteByQuizId(quizId, _lifetime.Token));
            await SyncFromEditorAsync(_lifetime.Token);
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                if (!_disposed)
                {
                    EmptyMessage = FormatLoadError(ex);
                }
            }
        }
    }

    private bool CanClearAttempts() => HasAttempts;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _lifetime.Cancel();
        lock (_gate)
        {
            foreach (var row in Attempts)
            {
                row.CancelDetailLoads();
            }
        }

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
            // Match student host/API: persisted quiz mode, not the unsaved editor draft.
            var taking = await _shell.UseAttemptServiceAsync(service =>
                service.GetTakingSettings(editor.Code, cancellationToken));
            if (IsStale(generation))
            {
                return;
            }

            trackingEnabled = !taking.Practice;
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

            var quizChanged = quizId != _quizId;
            var trackingChanged = trackingEnabled != _trackingEnabled;
            _quizId = quizId;
            _trackingEnabled = trackingEnabled;

            if (!trackingEnabled)
            {
                if (quizChanged
                    || trackingChanged
                    || HasAttempts
                    || EmptyMessage != CollectionDisabledEmptyMessage)
                {
                    ClearAttemptsUnlocked(CollectionDisabledEmptyMessage);
                }

                return;
            }

            if (quizChanged || trackingChanged)
            {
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

            activeQuizId = quizId.Value;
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
        foreach (var row in Attempts)
        {
            row.CancelDetailLoads();
        }

        Attempts.Clear();
        HasAttempts = false;
        NotifyTabHeaderChanged();
        EmptyMessage = emptyMessage;
    }

    private Task<QuizAttemptDetail> LoadAttemptDetailAsync(
        Guid attemptId,
        CancellationToken _) =>
        _shell.UseAttemptServiceAsync(service => service.GetDetail(attemptId, _lifetime.Token));

    private void SyncAttempts(
        IReadOnlyList<QuizAttemptSummary> summaries,
        int generation,
        Guid expectedQuizId)
    {
        var ordered = summaries
            .OrderByDescending(item => item.OpenedAt)
            .ToList();

        lock (_gate)
        {
            if (IsStale(generation) || _quizId != expectedQuizId)
            {
                return;
            }

            // Last-wins if a bad payload somehow repeats an attempt id — avoid throwing inside the poll lock.
            var existingById = new Dictionary<Guid, QuizAttemptRowViewModel>();
            foreach (var row in Attempts)
            {
                existingById[row.Id] = row;
            }
            var expanded = Attempts
                .Where(row => row.IsExpanded)
                .Select(row => row.Id)
                .ToHashSet();

            var next = new List<QuizAttemptRowViewModel>(ordered.Count);
            foreach (var summary in ordered)
            {
                if (existingById.TryGetValue(summary.Id, out var existing) && existing.Matches(summary))
                {
                    next.Add(existing);
                    continue;
                }

                if (existingById.TryGetValue(summary.Id, out var replaced))
                {
                    replaced.CancelDetailLoads();
                }

                var row = new QuizAttemptRowViewModel(
                    summary,
                    LoadAttemptDetailAsync,
                    ResolveSelectedMarkScale);
                if (expanded.Contains(row.Id) && row.CanExpand)
                {
                    row.IsExpanded = true;
                }

                next.Add(row);
            }

            AttemptSyncCount++;

            for (var i = 0; i < next.Count; i++)
            {
                next[i].IsAlternateRow = (i & 1) == 1;
            }

            if (Attempts.Count == next.Count
                && Attempts.Zip(next, ReferenceEquals).All(same => same))
            {
                return;
            }

            var shared = Math.Min(Attempts.Count, next.Count);
            for (var i = 0; i < shared; i++)
            {
                if (!ReferenceEquals(Attempts[i], next[i]))
                {
                    Attempts[i] = next[i];
                }
            }

            for (var i = shared; i < next.Count; i++)
            {
                Attempts.Add(next[i]);
            }

            while (Attempts.Count > next.Count)
            {
                Attempts[^1].CancelDetailLoads();
                Attempts.RemoveAt(Attempts.Count - 1);
            }

            foreach (var row in existingById.Values.Where(row => !next.Contains(row)))
            {
                row.CancelDetailLoads();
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

    private async Task LoadNameColumnWidthAsync()
    {
        try
        {
            var preferences = await _shell.UseUiPreferencesStoreAsync(
                store => store.Load(_lifetime.Token));
            if (_disposed)
            {
                return;
            }

            _suppressNameColumnWidthSave = true;
            try
            {
                NameColumnWidth = preferences.Normalized().AttemptsNameColumnWidth;
            }
            finally
            {
                _suppressNameColumnWidthSave = false;
            }
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    partial void OnNameColumnWidthChanged(double value)
    {
        if (_suppressNameColumnWidthSave || _disposed)
        {
            return;
        }

        var normalized = new UiPreferences(UiPreferences.DefaultTreePaneWidth, AttemptsNameColumnWidth: value)
            .Normalized()
            .AttemptsNameColumnWidth;
        if (Math.Abs(normalized - value) > 0.01)
        {
            NameColumnWidth = normalized;
            return;
        }

        _ = PersistNameColumnWidthAsync(normalized);
    }

    private async Task PersistNameColumnWidthAsync(double width)
    {
        try
        {
            await _nameColumnWidthSave.RunAsync(async cancellationToken =>
            {
                await Task.Delay(300, cancellationToken);
                await _shell.UseUiPreferencesStoreAsync(store =>
                    store.Update(
                        current => current with { AttemptsNameColumnWidth = width },
                        cancellationToken));
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private sealed class DebounceGate
    {
        private CancellationTokenSource? _cts;

        public async Task RunAsync(Func<CancellationToken, Task> action)
        {
            if (_cts is not null)
            {
                await _cts.CancelAsync();
                _cts.Dispose();
            }

            var cts = new CancellationTokenSource();
            _cts = cts;
            await action(cts.Token);
        }
    }
}
