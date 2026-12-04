using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Controls.Notifications;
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
    private readonly AttemptAnswersWindowController _answers;

    public QuizAttemptsPanelViewModel(MainViewModel shell, Func<QuizEditorViewModel?> selectedEditor)
    {
        _shell = shell;
        _selectedEditor = selectedEditor;
        _answers = new AttemptAnswersWindowController(
            () => _disposed,
            () => _lifetime.Token,
            LoadAttemptDetailAsync);
        ErrorAnalysis = new QuizErrorAnalysisViewModel(
            DiscussQuestion,
            (quizId, cancellationToken) =>
                _shell.Services.For<IQuizAnalyticsService>().UseAsync(service =>
                    service.GetReport(quizId, cancellationToken)),
            _lifetime.Token);
        BuildReviewUrlAsync = BuildReviewUrlCoreAsync;
        LaunchReviewUrlAsync = ShellDialogs.OpenUriAsync;
        _ = LoadNameColumnWidthAsync();
        _ = PollLoopAsync(_lifetime.Token);
    }

    public QuizErrorAnalysisViewModel ErrorAnalysis { get; }

    /// <summary>
    /// Test seam for classroom discussion URLs.
    /// </summary>
    internal Func<Guid, Guid?, bool, Task<string>> BuildReviewUrlAsync { get; set; }

    /// <summary>
    /// Test seam for opening the classroom discussion page.
    /// </summary>
    internal Func<string, Task> LaunchReviewUrlAsync { get; set; }

    [ObservableProperty]
    public partial double NameColumnWidth { get; set; } = UiPreferences.DefaultAttemptsNameColumnWidth;

    /// <summary>
    /// Test seam for confirmation dialogs (defaults to <see cref="ShellDialogs.ConfirmAsync"/>).
    /// </summary>
    internal Func<string, string, Task<bool>> ConfirmAsync { get; set; } = ShellDialogs.ConfirmAsync;

    /// <summary>
    /// Test seam for the answers snapshot window (defaults to a real owned window).
    /// </summary>
    internal Action<QuizAttemptAnswersViewModel> ShowAnswers
    {
        get => _answers.ShowAnswers;
        set => _answers.ShowAnswers = value;
    }

    internal Action ActivateAnswers
    {
        get => _answers.ActivateAnswers;
        set => _answers.ActivateAnswers = value;
    }

    internal Action CloseAnswers
    {
        get => _answers.CloseAnswers;
        set => _answers.CloseAnswers = value;
    }

    internal QuizAttemptAnswersViewModel? OpenAnswersViewModel => _answers.OpenAnswersViewModel;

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
    [NotifyPropertyChangedFor(nameof(ShowToolbar))]
    [NotifyPropertyChangedFor(nameof(ShowStudentsList))]
    [NotifyPropertyChangedFor(nameof(ShowEmptyMessage))]
    [NotifyPropertyChangedFor(nameof(IsErrorAnalysisVisible))]
    public partial bool HasAttempts { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenClassDiscussionCommand))]
    public partial bool HasSubmittedAttempts { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowToolbar))]
    [NotifyPropertyChangedFor(nameof(IsErrorAnalysisVisible))]
    [NotifyPropertyChangedFor(nameof(ShowEmptyMessage))]
    public partial bool ShowResultsChrome { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowStudentsView))]
    [NotifyPropertyChangedFor(nameof(ShowStudentsList))]
    [NotifyPropertyChangedFor(nameof(IsErrorAnalysisVisible))]
    [NotifyPropertyChangedFor(nameof(ShowEmptyMessage))]
    public partial bool ShowErrorAnalysis { get; set; }

    public bool ShowToolbar => ShowResultsChrome || HasAttempts;

    public bool ShowStudentsView => !ShowErrorAnalysis;

    public bool ShowStudentsList => !ShowErrorAnalysis && HasAttempts;

    public bool IsErrorAnalysisVisible => ShowErrorAnalysis && ShowToolbar;

    public bool ShowEmptyMessage => !ShowStudentsList && !IsErrorAnalysisVisible;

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
                ResetErrorAnalysisUnlocked(pendingLoad: quizId is not null);
            }
        }

        NotifyMarkScaleChanged();
        _ = SyncFromEditorAsync(_lifetime.Token);
    }

    /// <summary>
    /// Re-read taking settings and attempts for the current quiz without waiting for the poll tick.
    /// </summary>
    public void RefreshNow() => _ = SyncFromEditorAsync(_lifetime.Token);

    /// <summary>
    /// Quiz text/key/image changed: reload «Разбор ошибок» even if the attempt list is unchanged.
    /// </summary>
    public void NotifyQuizContentChanged()
    {
        if (_disposed)
        {
            return;
        }

        ErrorAnalysis.NotifyContentChanged();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task OpenAnswersAsync(QuizAttemptRowViewModel? row) => _answers.OpenAsync(row);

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
            await _shell.Services.For<IQuizAttemptService>().UseAsync(service =>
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
            await _shell.Services.For<IQuizAttemptService>().UseAsync(service =>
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

    [RelayCommand]
    private void ShowStudents() => ShowErrorAnalysis = false;

    [RelayCommand]
    private void ShowErrorAnalysisView() => ShowErrorAnalysis = true;

    [RelayCommand(CanExecute = nameof(CanOpenClassDiscussion))]
    private async Task OpenClassDiscussionAsync()
    {
        Guid quizId;
        lock (_gate)
        {
            if (_disposed || !_quizId.HasValue || !HasSubmittedAttempts)
            {
                return;
            }

            quizId = _quizId.Value;
        }

        await OpenReviewAsync(quizId, questionId: null);
    }

    private bool CanOpenClassDiscussion() => HasSubmittedAttempts;

    private void DiscussQuestion(Guid questionId)
    {
        Guid quizId;
        lock (_gate)
        {
            if (_disposed || !_quizId.HasValue)
            {
                return;
            }

            quizId = _quizId.Value;
        }

        _ = OpenReviewAsync(quizId, questionId);
    }

    private async Task OpenReviewAsync(Guid quizId, Guid? questionId)
    {
        try
        {
            var url = await BuildReviewUrlAsync(quizId, questionId, ErrorAnalysis.SortHardestFirst);
            await LaunchReviewUrlAsync(url);
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            var message = $"Не удалось открыть разбор: {FormatExceptionDetail(ex)}";
            _shell.Notifier.Show(message, NotificationType.Error);
        }
    }

    private async Task<string> BuildReviewUrlCoreAsync(Guid quizId, Guid? questionId, bool hardestFirst)
    {
        var server = _shell.ReviewServer
            ?? throw new InvalidOperationException("Сервер разбора недоступен.");
        await server.EnsureStartedAsync(_lifetime.Token);
        return server.BuildReviewUrl(quizId, questionId, hardestFirst);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _lifetime.Cancel();
        _answers.CloseOpen();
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
                    ResetErrorAnalysisUnlocked();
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
            var taking = await _shell.Services.For<IQuizAttemptService>().UseAsync(service =>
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
                    ResetErrorAnalysisUnlocked(pendingLoad: true);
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
            ShowResultsChrome = trackingEnabled;

            if (!trackingEnabled)
            {
                if (quizChanged
                    || trackingChanged
                    || HasAttempts
                    || EmptyMessage != CollectionDisabledEmptyMessage)
                {
                    ClearAttemptsUnlocked(CollectionDisabledEmptyMessage);
                    ResetErrorAnalysisUnlocked();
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
            var summaries = await _shell.Services.For<IQuizAttemptService>().UseAsync(service =>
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
        _answers.CloseOpen();
        Attempts.Clear();
        HasAttempts = false;
        HasSubmittedAttempts = false;
        NotifyTabHeaderChanged();
        EmptyMessage = emptyMessage;
    }

    private void ResetErrorAnalysisUnlocked(bool pendingLoad = false)
    {
        ShowResultsChrome = _quizId is not null && _trackingEnabled;
        ErrorAnalysis.Reset(pendingLoad);
    }

    private void UpdateAnalyticsRevisionUnlocked()
    {
        var submitted = Attempts.Where(row => row.IsSubmitted).ToList();
        HasSubmittedAttempts = submitted.Count > 0;
        DateTimeOffset? latest = submitted.Count == 0
            ? null
            : submitted.Max(row => row.SubmittedAt);
        if (_quizId is Guid quizId)
        {
            ErrorAnalysis.NotifyRevision(quizId, submitted.Count, latest);
        }
    }

    partial void OnShowErrorAnalysisChanged(bool value) => ErrorAnalysis.SetVisible(value);

    private Task<QuizAttemptDetail> LoadAttemptDetailAsync(
        Guid attemptId,
        CancellationToken cancellationToken) =>
        _shell.Services.For<IQuizAttemptService>().UseAsync(service =>
            service.GetDetail(attemptId, cancellationToken));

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

            var next = new List<QuizAttemptRowViewModel>(ordered.Count);
            foreach (var summary in ordered)
            {
                if (existingById.TryGetValue(summary.Id, out var existing)
                    && (existing.Matches(summary) || existing.TryApplyOpenedProgress(summary)))
                {
                    next.Add(existing);
                    continue;
                }

                next.Add(new QuizAttemptRowViewModel(summary, ResolveSelectedMarkScale));
            }

            AttemptSyncCount++;
            NotifyOpenAnswersUnlocked(ordered);

            for (var i = 0; i < next.Count; i++)
            {
                next[i].IsAlternateRow = (i & 1) == 1;
            }

            if (Attempts.Count != next.Count
                || !Attempts.Zip(next, ReferenceEquals).All(same => same))
            {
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
                    Attempts.RemoveAt(Attempts.Count - 1);
                }

                HasAttempts = Attempts.Count > 0;
                NotifyTabHeaderChanged();
                if (!HasAttempts)
                {
                    EmptyMessage = "Пока нет попыток.";
                }
            }

            // 0→0 reuse still has to unstick «Разбор ошибок» after Reset(pendingLoad: true).
            UpdateAnalyticsRevisionUnlocked();
        }
    }

    private void NotifyOpenAnswersUnlocked(IReadOnlyList<QuizAttemptSummary> summaries) =>
        _answers.NotifyListRevision(summaries);

    /// <summary>
    /// Test seam and window <c>Closed</c> handler: drop the snapshot and
    /// invalidate any in-flight <see cref="IQuizAttemptService.GetDetail"/>.
    /// </summary>
    internal void NotifyAnswersWindowClosed() => _answers.NotifyWindowClosed();

    private void NotifyTabHeaderChanged() => OnPropertyChanged(nameof(TabHeader));

    private static string FormatLoadError(Exception ex) =>
        $"Не удалось загрузить попытки: {FormatExceptionDetail(ex)}";

    private static string FormatExceptionDetail(Exception ex)
    {
        return string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message.Trim();
    }

    private async Task LoadNameColumnWidthAsync()
    {
        try
        {
            var preferences = await _shell.Services.For<IUiPreferencesStore>().UseAsync(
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
                await _shell.Services.For<IUiPreferencesStore>().UseAsync(store =>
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
}
