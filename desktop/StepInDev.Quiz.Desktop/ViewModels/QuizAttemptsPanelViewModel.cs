using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Views;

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
    private readonly object _answersGate = new();
    private int _answersLoadGeneration;
    private Guid? _loadingAttemptId;
    private CancellationTokenSource? _answersLoadCts;
    private CancellationTokenSource? _answersSnapshotCts;
    private QuizAttemptAnswersViewModel? _openAnswers;
    private QuizAttemptAnswersWindow? _answersWindow;
    private AnalyticsRevision _currentAnalyticsRevision;
    private AnalyticsRevision? _loadedAnalyticsRevision;
    private int _errorAnalysisLoadGeneration;
    private int _quizContentStamp;

    public QuizAttemptsPanelViewModel(MainViewModel shell, Func<QuizEditorViewModel?> selectedEditor)
    {
        _shell = shell;
        _selectedEditor = selectedEditor;
        ShowAnswers = ShowAnswersCore;
        ActivateAnswers = ActivateAnswersCore;
        CloseAnswers = CloseAnswersCore;
        ErrorAnalysis = new QuizErrorAnalysisViewModel(DiscussQuestion);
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
    internal Action<QuizAttemptAnswersViewModel> ShowAnswers { get; set; }

    internal Action ActivateAnswers { get; set; }

    internal Action CloseAnswers { get; set; }

    internal QuizAttemptAnswersViewModel? OpenAnswersViewModel => _openAnswers;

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
                ResetErrorAnalysisUnlocked();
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
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _quizContentStamp++;
            _currentAnalyticsRevision = _currentAnalyticsRevision with { ContentStamp = _quizContentStamp };
            _loadedAnalyticsRevision = null;
        }

        if (ShowErrorAnalysis)
        {
            _ = RefreshErrorAnalysisAsync();
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task OpenAnswersAsync(QuizAttemptRowViewModel? row)
    {
        if (row is null || !row.CanViewAnswers || _disposed)
        {
            return;
        }

        int generation;
        QuizAttemptAnswersViewModel viewModel;
        lock (_answersGate)
        {
            if (_disposed)
            {
                return;
            }

            if (_openAnswers is { } open
                && open.AttemptId == row.Id
                && !open.HasError
                && (open.Items.Count > 0 || _loadingAttemptId == row.Id))
            {
                // Keep this snapshot; drop any in-flight load for another student.
                if (_loadingAttemptId is Guid loading && loading != row.Id)
                {
                    CancelAnswersLoad();
                }

                ActivateAnswers();
                return;
            }

            if (_loadingAttemptId == row.Id)
            {
                ActivateAnswers();
                return;
            }

            generation = CancelAnswersLoad();
            ReleaseAnswersSnapshot();
            var loadCts = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            _answersLoadCts = loadCts;
            _loadingAttemptId = row.Id;
            viewModel = new QuizAttemptAnswersViewModel(row, LoadAttemptDetailAsync, loadCts.Token);
            viewModel.IsLoading = true;
            _openAnswers = viewModel;
            ShowAnswers(viewModel);
        }

        try
        {
            await viewModel.LoadSnapshotAsync();
        }
        catch (OperationCanceledException)
        {
            return;
        }

        lock (_answersGate)
        {
            if (_disposed || generation != _answersLoadGeneration)
            {
                return;
            }

            ReleaseAnswersSnapshot();
            _answersSnapshotCts = _answersLoadCts;
            _answersLoadCts = null;
            _loadingAttemptId = null;
        }
    }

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
            ErrorAnalysis.ShowError(message);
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
        CloseOpenAnswers();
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
                    ResetErrorAnalysisUnlocked();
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
        CloseOpenAnswers();
        Attempts.Clear();
        HasAttempts = false;
        HasSubmittedAttempts = false;
        _currentAnalyticsRevision = default;
        NotifyTabHeaderChanged();
        EmptyMessage = emptyMessage;
    }

    private void ResetErrorAnalysisUnlocked()
    {
        ShowResultsChrome = _quizId is not null && _trackingEnabled;
        _loadedAnalyticsRevision = null;
        _quizContentStamp = 0;
        ErrorAnalysis.Reset();
        Interlocked.Increment(ref _errorAnalysisLoadGeneration);
    }

    private void UpdateAnalyticsRevisionUnlocked()
    {
        var submitted = Attempts.Where(row => row.IsSubmitted).ToList();
        HasSubmittedAttempts = submitted.Count > 0;
        DateTimeOffset? latest = submitted.Count == 0
            ? null
            : submitted.Max(row => row.SubmittedAt);
        _currentAnalyticsRevision = new AnalyticsRevision(submitted.Count, latest, _quizContentStamp);
    }

    partial void OnShowErrorAnalysisChanged(bool value)
    {
        if (value)
        {
            _ = RefreshErrorAnalysisAsync();
        }
    }


    private async Task RefreshErrorAnalysisAsync()
    {
        Guid quizId;
        AnalyticsRevision revision;
        int generation;
        lock (_gate)
        {
            if (_disposed || !ShowErrorAnalysis || !_quizId.HasValue)
            {
                return;
            }

            quizId = _quizId.Value;
            revision = _currentAnalyticsRevision;
            if (_loadedAnalyticsRevision == revision && (ErrorAnalysis.HasQuestions || revision.Count == 0))
            {
                return;
            }

            generation = Interlocked.Increment(ref _errorAnalysisLoadGeneration);
        }

        if (revision.Count == 0)
        {
            ErrorAnalysis.ShowNoSubmittedAttempts();
            lock (_gate)
            {
                if (generation == _errorAnalysisLoadGeneration)
                {
                    _loadedAnalyticsRevision = revision;
                }
            }

            return;
        }

        ErrorAnalysis.IsLoading = true;
        try
        {
            var report = await _shell.Services.For<IQuizAnalyticsService>().UseAsync(service =>
                service.GetReport(quizId, _lifetime.Token));
            lock (_gate)
            {
                if (_disposed || generation != _errorAnalysisLoadGeneration)
                {
                    return;
                }

                ErrorAnalysis.ApplyReport(report);
                _loadedAnalyticsRevision = revision;
            }
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                if (_disposed || generation != _errorAnalysisLoadGeneration)
                {
                    return;
                }

                ErrorAnalysis.ShowError($"Не удалось загрузить разбор ошибок: {FormatExceptionDetail(ex)}");
            }
        }
    }

    private readonly record struct AnalyticsRevision(int Count, DateTimeOffset? Latest, int ContentStamp = 0);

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
                Attempts.RemoveAt(Attempts.Count - 1);
            }

            HasAttempts = Attempts.Count > 0;
            NotifyTabHeaderChanged();
            if (!HasAttempts)
            {
                EmptyMessage = "Пока нет попыток.";
            }

            UpdateAnalyticsRevisionUnlocked();
        }

        if (ShowErrorAnalysis)
        {
            _ = RefreshErrorAnalysisAsync();
        }
    }

    private void NotifyOpenAnswersUnlocked(IReadOnlyList<QuizAttemptSummary> summaries)
    {
        QuizAttemptAnswersViewModel? open;
        lock (_answersGate)
        {
            open = _openAnswers;
        }

        if (open is null)
        {
            return;
        }

        var matching = summaries.FirstOrDefault(item => item.Id == open.AttemptId);
        open.NotifyListRevision(matching);
    }

    private void CloseOpenAnswers()
    {
        bool close;
        lock (_answersGate)
        {
            CancelAnswersLoad();
            ReleaseAnswersSnapshot();
            close = _openAnswers is not null || _answersWindow is not null;
            _openAnswers = null;
        }

        if (close)
        {
            CloseAnswers();
        }
    }

    /// <summary>
    /// Test seam and window <c>Closed</c> handler: drop the snapshot and
    /// invalidate any in-flight <see cref="IQuizAttemptService.GetDetail"/>.
    /// </summary>
    internal void NotifyAnswersWindowClosed()
    {
        lock (_answersGate)
        {
            CancelAnswersLoad();
            ReleaseAnswersSnapshot();
            _answersWindow = null;
            _openAnswers = null;
        }
    }

    private int CancelAnswersLoad()
    {
        var generation = Interlocked.Increment(ref _answersLoadGeneration);
        _loadingAttemptId = null;
        if (_answersLoadCts is not null)
        {
            _answersLoadCts.Cancel();
            _answersLoadCts.Dispose();
            _answersLoadCts = null;
        }

        return generation;
    }

    private void ReleaseAnswersSnapshot()
    {
        if (_answersSnapshotCts is null)
        {
            return;
        }

        _answersSnapshotCts.Cancel();
        _answersSnapshotCts.Dispose();
        _answersSnapshotCts = null;
    }

    private void ShowAnswersCore(QuizAttemptAnswersViewModel viewModel)
    {
        if (_answersWindow is null)
        {
            var window = new QuizAttemptAnswersWindow
            {
                DataContext = viewModel
            };
            window.Closed += OnAnswersWindowClosed;
            _answersWindow = window;
            var owner = ShellDialogs.GetOwnerWindow();
            if (owner is not null)
            {
                window.Show(owner);
            }
            else
            {
                window.Show();
            }

            return;
        }

        _answersWindow.DataContext = viewModel;
        _answersWindow.Activate();
    }

    private void ActivateAnswersCore() => _answersWindow?.Activate();

    private void CloseAnswersCore()
    {
        var window = _answersWindow;
        if (window is null)
        {
            return;
        }

        _answersWindow = null;
        window.Closed -= OnAnswersWindowClosed;
        window.Close();
    }

    private void OnAnswersWindowClosed(object? sender, EventArgs e)
    {
        if (sender is Window window)
        {
            window.Closed -= OnAnswersWindowClosed;
        }

        NotifyAnswersWindowClosed();
    }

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
