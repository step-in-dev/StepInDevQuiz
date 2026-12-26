using System.Diagnostics;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Attempts;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizAttemptsPanelViewModel
    : AttemptsPanelViewModelBase<QuizEditorViewModel, QuizAttemptRowViewModel>
{
    internal const string CollectionDisabledEmptyMessage =
        AttemptPanelRunStateHelper.CollectionDisabledEmptyMessage;

    private readonly AttemptAnswersWindowController _answers;

    public QuizAttemptsPanelViewModel(MainViewModel shell, Func<QuizEditorViewModel?> selectedEditor)
        : base(shell, selectedEditor, "Выберите тест.")
    {
        _answers = CreateAnswersController();
        ErrorAnalysis = new QuizErrorAnalysisViewModel(
            DiscussQuestion,
            (quizId, runId, cancellationToken) => Shell.Services.For<IQuizAnalyticsService>().UseAsync(service =>
                service.GetReport(quizId, runId, cancellationToken)),
            Lifetime.Token);
        BuildReviewUrlAsync = BuildReviewUrlCoreAsync;
        LaunchReviewUrlAsync = ShellDialogs.OpenUriAsync;
        StartPolling();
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

    public bool ShowMarkColumn
    {
        get
        {
            var editor = SelectedEditor();
            if (editor is null || editor.Mode != Domain.Quizzes.QuizMode.Control)
            {
                return false;
            }

            return ResolveSelectedMarkScale() is not null;
        }
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenClassDiscussionCommand))]
    public partial bool HasSubmittedAttempts { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowStudentsView))]
    [NotifyPropertyChangedFor(nameof(ShowStudentsList))]
    [NotifyPropertyChangedFor(nameof(IsErrorAnalysisVisible))]
    [NotifyPropertyChangedFor(nameof(ShowEmptyMessage))]
    public partial bool ShowErrorAnalysis { get; set; }

    public bool ShowStudentsView => !ShowErrorAnalysis;

    public bool ShowStudentsList => !ShowErrorAnalysis && HasAttempts;

    public bool IsErrorAnalysisVisible => ShowErrorAnalysis && ShowToolbar;

    public override bool ShowEmptyMessage => !ShowStudentsList && !IsErrorAnalysisVisible;

    public override bool ShowSelectionBar => ShowStudentsList && Selection.HasSelection;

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

    /// <summary>
    /// Quiz text/key/image changed: reload «Разбор ошибок» even if the attempt list is unchanged.
    /// </summary>
    public void NotifyQuizContentChanged()
    {
        if (IsDisposed)
        {
            return;
        }

        ErrorAnalysis.NotifyContentChanged();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task OpenAnswersAsync(QuizAttemptRowViewModel? row) => _answers.OpenAsync(row);

    [RelayCommand]
    private void ShowStudents() => ShowErrorAnalysis = false;

    [RelayCommand]
    private void ShowErrorAnalysisView() => ShowErrorAnalysis = true;

    [RelayCommand(CanExecute = nameof(CanOpenClassDiscussion))]
    private async Task OpenClassDiscussionAsync()
    {
        Guid quizId;
        lock (Gate)
        {
            if (IsDisposed || !OwnerId.HasValue || !HasSubmittedAttempts)
            {
                return;
            }

            quizId = OwnerId.Value;
        }

        await OpenReviewAsync(quizId, questionId: null);
    }

    private bool CanOpenClassDiscussion() => HasSubmittedAttempts;

    private void DiscussQuestion(Guid questionId)
    {
        Guid quizId;
        lock (Gate)
        {
            if (IsDisposed || !OwnerId.HasValue)
            {
                return;
            }

            quizId = OwnerId.Value;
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
            Shell.Notifier.Show(message, NotificationType.Error);
        }
    }

    private async Task<string> BuildReviewUrlCoreAsync(Guid quizId, Guid? questionId, bool hardestFirst)
    {
        var server = Shell.ReviewServer
            ?? throw new InvalidOperationException("Сервер разбора недоступен.");
        await server.EnsureStartedAsync(Lifetime.Token);
        return server.BuildReviewUrl(quizId, questionId, hardestFirst, RunsController.EffectiveRunId);
    }

    /// <summary>
    /// Test seam and window <c>Closed</c> handler: drop the snapshot and
    /// invalidate any in-flight <see cref="IQuizAttemptService.GetDetail"/>.
    /// </summary>
    internal void NotifyAnswersWindowClosed() => _answers.NotifyWindowClosed();

    private MarkScaleContent? ResolveSelectedMarkScale()
    {
        var editor = SelectedEditor();
        if (editor?.MarkScaleId is not Guid scaleId)
        {
            return null;
        }

        return Shell.MarkScales.FirstOrDefault(scale => scale.Id == scaleId);
    }

    private Task<QuizAttemptDetail> LoadAttemptDetailAsync(
        Guid attemptId,
        CancellationToken cancellationToken) =>
        Shell.Services.For<IQuizAttemptService>().UseAsync(service =>
            service.GetDetail(attemptId, cancellationToken));

    private void ResetErrorAnalysisUnlocked(bool pendingLoad = false)
    {
        ShowResultsChrome = OwnerId is not null && TrackingEnabled;
        ErrorAnalysis.Reset(pendingLoad);
    }

    partial void OnShowErrorAnalysisChanged(bool value)
    {
        ErrorAnalysis.SetVisible(value);
        if (value)
        {
            Selection.Clear(Attempts);
        }

        OnPropertyChanged(nameof(ShowSelectionBar));
    }

    protected override string FormatClearAttemptsConfirmMessage(int count) =>
        $"Удалить все результаты по этому тесту ({count})?";

    protected override Guid? ResolveOwnerId(QuizEditorViewModel? editor) => editor?.Id;

    protected override async Task<bool> LoadTrackingEnabledAsync(
        QuizEditorViewModel editor,
        CancellationToken cancellationToken)
    {
        // Match student host/API: persisted quiz mode, not the unsaved editor draft.
        var taking = await Shell.Services.For<IQuizAttemptService>().UseAsync(service =>
            service.GetTakingSettings(editor.Code, cancellationToken));
        return !taking.Practice;
    }

    protected override async Task<(IReadOnlyList<IAttemptRunSummary> Runs, DateTimeOffset? LastAttemptAt)>
        LoadRunsOverviewAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        var overview = await Shell.Services.For<IQuizRunService>().UseAsync(service =>
            service.ListByQuizId(ownerId, cancellationToken));
        return (overview.Runs, overview.QuizLastAttemptAt);
    }

    protected override async Task LoadAndSyncSummariesAsync(
        Guid ownerId,
        int generation,
        CancellationToken cancellationToken)
    {
        var summaries = await Shell.Services.For<IQuizAttemptService>().UseAsync(service =>
            service.ListByQuizId(ownerId, RunsController.EffectiveRunId, cancellationToken));
        SyncAttempts(
            summaries,
            generation,
            ownerId,
            new AttemptRowAdapter<QuizAttemptSummary>(
                summary => summary.Id,
                summary => summary.RunId,
                summary => summary.OpenedAt,
                (existing, summary) => existing.Matches(summary) || existing.TryApplyOpenedProgress(summary),
                summary => new QuizAttemptRowViewModel(summary, ResolveSelectedMarkScale),
                ordered => _answers.NotifyListRevision(ordered)));
    }

    protected override void SyncOwnerLastAttemptAt(Guid ownerId, DateTimeOffset? lastAttemptAt) =>
        Shell.QuizWorkspace.SyncQuizLastAttemptAt(ownerId, lastAttemptAt);

    protected override void OnOwnerSwitchedUnlocked(Guid? ownerId) =>
        ResetErrorAnalysisUnlocked(pendingLoad: ownerId is not null);

    protected override void OnAfterEditorChanged() => NotifyMarkScaleChanged();

    protected override void OnOwnerClearedUnlocked() => ResetErrorAnalysisUnlocked();

    protected override void OnTrackingLoadFailedUnlocked() =>
        ResetErrorAnalysisUnlocked(pendingLoad: true);

    protected override void OnTrackingDisabledUnlocked() => ResetErrorAnalysisUnlocked();

    protected override void OnAttemptsClearedUnlocked()
    {
        _answers.CloseOpen();
        HasSubmittedAttempts = false;
    }

    protected override void OnAfterSyncUnlocked()
    {
        // 0→0 reuse still has to unstick «Разбор ошибок» after Reset(pendingLoad: true).
        var submitted = Attempts.Where(row => row.IsSubmitted).ToList();
        HasSubmittedAttempts = submitted.Count > 0;
        DateTimeOffset? latest = submitted.Count == 0
            ? null
            : submitted.Max(row => row.SubmittedAt);
        if (OwnerId is Guid quizId)
        {
            ErrorAnalysis.NotifyRevision(quizId, submitted.Count, latest, RunsController.EffectiveRunId);
        }
    }

    protected override void OnHasAttemptsChangedCore(bool value)
    {
        OnPropertyChanged(nameof(ShowStudentsList));
        OnPropertyChanged(nameof(IsErrorAnalysisVisible));
    }

    protected override void OnShowResultsChromeChangedCore(bool value)
    {
        OnPropertyChanged(nameof(IsErrorAnalysisVisible));
        OnPropertyChanged(nameof(ShowEmptyMessage));
    }

    protected override void OnDisposing()
    {
        _answers.CloseOpen();
        _answers.ClearImageCache();
    }

    protected override async Task<IAttemptRunSummary> StartNewRunServiceAsync(
        Guid ownerId,
        string? name,
        CancellationToken cancellationToken) =>
        await Shell.Services.For<IQuizRunService>().UseAsync(service =>
            service.StartNewRun(ownerId, name, cancellationToken));

    protected override Task RenameRunServiceAsync(
        Guid runId,
        string name,
        CancellationToken cancellationToken) =>
        Shell.Services.For<IQuizRunService>().UseAsync(service =>
            service.RenameRun(runId, name, cancellationToken));

    protected override Task SetActiveRunServiceAsync(
        Guid runId,
        CancellationToken cancellationToken) =>
        Shell.Services.For<IQuizRunService>().UseAsync(service =>
            service.SetActiveRun(runId, cancellationToken));

    protected override Task DeleteRunServiceAsync(
        Guid runId,
        CancellationToken cancellationToken) =>
        Shell.Services.For<IQuizRunService>().UseAsync(service =>
            service.DeleteRun(runId, cancellationToken));

    protected override Task<int> MoveAttemptsServiceAsync(
        IReadOnlyList<Guid> attemptIds,
        Guid targetRunId,
        CancellationToken cancellationToken) =>
        Shell.Services.For<IQuizRunService>().UseAsync(service =>
            service.MoveAttempts(attemptIds, targetRunId, cancellationToken));

    protected override async Task<(IAttemptRunSummary NewRun, int MovedCount)> MoveAttemptsToNewRunServiceAsync(
        IReadOnlyList<Guid> attemptIds,
        string? name,
        CancellationToken cancellationToken)
    {
        var result = await Shell.Services.For<IQuizRunService>().UseAsync(service =>
            service.MoveAttemptsToNewRun(attemptIds, name, cancellationToken));
        return (result.NewRun, result.MovedCount);
    }

    protected override Task RenameAttemptServiceAsync(
        Guid attemptId,
        string fullName,
        CancellationToken cancellationToken) =>
        Shell.Services.For<IQuizAttemptService>().UseAsync(service =>
            service.RenameAttempt(attemptId, fullName, cancellationToken));

    protected override Task DeleteAttemptServiceAsync(
        Guid attemptId,
        CancellationToken cancellationToken) =>
        Shell.Services.For<IQuizAttemptService>().UseAsync(service =>
            service.DeleteAttempt(attemptId, cancellationToken));

    protected override Task DeleteAttemptsServiceAsync(
        IReadOnlyList<Guid> attemptIds,
        CancellationToken cancellationToken) =>
        Shell.Services.For<IQuizAttemptService>().UseAsync(service =>
            service.DeleteAttempts(attemptIds, cancellationToken));

    protected override Task DeleteAllAttemptsServiceAsync(
        Guid ownerId,
        CancellationToken cancellationToken) =>
        Shell.Services.For<IQuizAttemptService>().UseAsync(service =>
            service.DeleteByQuizId(ownerId, cancellationToken));
}
