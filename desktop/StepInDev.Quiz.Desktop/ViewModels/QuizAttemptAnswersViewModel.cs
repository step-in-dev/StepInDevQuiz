using System.Globalization;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizAttemptAnswersViewModel : ViewModelBase, IDisposable
{
    private readonly Func<Guid, CancellationToken, Task<QuizAttemptDetail>> _loadDetail;
    private readonly AttemptImagePreviewCache _images;
    private readonly LatestLoadTracker _loads;
    private readonly object _revisionGate = new();
    private readonly Dictionary<Guid, int> _promoteCounts = [];
    private readonly AttemptAnswerActions? _actions;
    private QuizAttemptSummary? _pendingSummary;
    private bool _frozen;

    public QuizAttemptAnswersViewModel(
        QuizAttemptRowViewModel row,
        Func<Guid, CancellationToken, Task<QuizAttemptDetail>> loadDetail,
        AttemptAnswerActions? actions = null,
        Func<string, CancellationToken, Task<QuizImageData?>>? loadImage = null,
        CancellationToken cancellationToken = default)
        : this(
            new QuizAttemptSummary(
                row.Id,
                row.FullName,
                row.Status,
                row.OpenedAt,
                row.SubmittedAt,
                row.Correct,
                row.Total,
                row.FocusLossCount,
                row.ClientIpAddress,
                row.ProgressUpdatedAt,
                row.CurrentQuestion,
                row.QuestionCount),
            loadDetail,
            actions,
            loadImage,
            cancellationToken)
    {
    }

    public QuizAttemptAnswersViewModel(
        QuizAttemptSummary summary,
        Func<Guid, CancellationToken, Task<QuizAttemptDetail>> loadDetail,
        AttemptAnswerActions? actions = null,
        Func<string, CancellationToken, Task<QuizImageData?>>? loadImage = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(summary);
        ArgumentException.ThrowIfNullOrWhiteSpace(summary.FullName);
        ArgumentNullException.ThrowIfNull(loadDetail);
        AttemptId = summary.Id;
        FullName = summary.FullName;
        _loadDetail = loadDetail;
        _images = new AttemptImagePreviewCache(loadImage);
        _loads = new LatestLoadTracker(cancellationToken);
        _actions = actions;
        Items = [];
        ErrorText = string.Empty;
        StaleMessage = string.Empty;
        ApplySnapshotMeta(
            summary.Status,
            summary.Correct,
            summary.Total,
            summary.ProgressUpdatedAt,
            summary.CurrentQuestion,
            summary.QuestionCount);
    }

    public Guid AttemptId { get; }

    [ObservableProperty]
    public partial string FullName { get; set; }

    public QuizAttemptStatus Status { get; private set; }

    public bool IsSubmitted => Status == QuizAttemptStatus.Submitted;

    public DateTimeOffset? ProgressUpdatedAt { get; private set; }

    public int? CurrentQuestion { get; private set; }

    public int? QuestionCount { get; private set; }

    [ObservableProperty]
    public partial string SnapshotTimeText { get; set; } = "—";

    [ObservableProperty]
    public partial string ScoreText { get; set; } = "—";

    [ObservableProperty]
    public partial string StatusText { get; set; } = "В процессе";

    [ObservableProperty]
    public partial string? StatusTooltipText { get; set; }

    [ObservableProperty]
    public partial bool HasQuestionProgress { get; set; }

    [ObservableProperty]
    public partial GridLength QuestionProgressFill { get; set; } =
        new(0, GridUnitType.Star);

    [ObservableProperty]
    public partial GridLength QuestionProgressRemainder { get; set; } =
        new(1, GridUnitType.Star);

    [ObservableProperty]
    public partial IReadOnlyList<AttemptAnswerItemViewModel> Items { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    [NotifyPropertyChangedFor(nameof(ShowErrorRetry))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial string ErrorText { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActionMessage))]
    public partial string ActionMessage { get; set; } = string.Empty;

    public bool HasActionMessage => ActionMessage.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLoading))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial bool IsStale { get; set; }

    [ObservableProperty]
    public partial string StaleMessage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowErrorRetry))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial bool CanRefresh { get; set; }

    public bool HasError => ErrorText.Length > 0;

    public bool ShowErrorRetry => HasError && !CanRefresh;

    public bool ShowLoading => IsLoading;

    public bool IsDeleted { get; private set; }

    internal bool IsDisposed => _loads.IsDisposed;

    public async Task LoadSnapshotAsync()
    {
        if (!_loads.TryBegin(out var loadCts, out var sequence))
        {
            return;
        }

        IsLoading = true;
        ErrorText = string.Empty;
        ActionMessage = string.Empty;
        var pendingAtStart = _pendingSummary;
        var keepLoadingOnCancel = false;
        try
        {
            var detail = await _loadDetail(AttemptId, loadCts.Token);
            loadCts.Token.ThrowIfCancellationRequested();
            if (!_loads.IsCurrent(sequence, loadCts))
            {
                return;
            }

            if (!AttemptAnswersReview.TryParse(detail, out var items, out var correct, out var total))
            {
                if (_loads.IsCurrent(sequence, loadCts))
                {
                    ErrorText = "Не удалось загрузить ответы.";
                }

                return;
            }

            var preparedImages = await _images.PrepareAsync(
                items.Select(item => item.ImageId),
                loadCts.Token);
            var submitted = (pendingAtStart?.Status ?? Status) == QuizAttemptStatus.Submitted;
            if (!_images.CommitItems(
                preparedImages,
                () => WrapItems(items, submitted, preparedImages),
                () => Items,
                wrapped => Items = wrapped,
                () => !_loads.IsCurrent(sequence, loadCts)))
            {
                return;
            }

            ApplyLoadedRevision(correct, total, pendingAtStart);
        }
        catch (OperationCanceledException)
        {
            // Still on screen with an empty body (e.g. Alice while Bob loads).
            keepLoadingOnCancel = Items.Count == 0;
        }
        catch (Exception)
        {
            if (_loads.IsCurrent(sequence, loadCts))
            {
                ErrorText = "Не удалось загрузить ответы.";
            }
        }
        finally
        {
            if (_loads.End(loadCts, keepLoadingOnCancel))
            {
                IsLoading = false;
            }
        }
    }

    internal void NotifyListRevision(QuizAttemptSummary? summary)
    {
        lock (_revisionGate)
        {
            if (summary is null)
            {
                MarkDeleted();
                return;
            }

            if (!string.Equals(FullName, summary.FullName, StringComparison.Ordinal))
            {
                FullName = summary.FullName;
            }

            if (IsDeleted)
            {
                RecoverFromDeleted(summary);
                return;
            }

            if (_frozen)
            {
                return;
            }

            if (summary.Status == QuizAttemptStatus.Submitted && Status != QuizAttemptStatus.Submitted)
            {
                MarkPending(summary, "Попытка отправлена.");
                return;
            }

            if (summary.Status == QuizAttemptStatus.Opened
                && IsNewer(summary.ProgressUpdatedAt, ProgressUpdatedAt))
            {
                MarkPending(summary, "Ученик обновил ответы.");
            }
        }
    }

    private bool CanExecuteRefresh() => !IsDeleted && !IsLoading && (CanRefresh || HasError);

    [RelayCommand(CanExecute = nameof(CanExecuteRefresh))]
    private async Task RefreshAsync()
    {
        if (!CanExecuteRefresh())
        {
            return;
        }

        try
        {
            await LoadSnapshotAsync();
        }
        catch (OperationCanceledException)
        {
            // panel disposed / window closed
        }
    }

    private void ApplySnapshotMeta(
        QuizAttemptStatus status,
        int? correct,
        int? total,
        DateTimeOffset? progressUpdatedAt,
        int? currentQuestion = null,
        int? questionCount = null)
    {
        ApplyListRevision(status, progressUpdatedAt, currentQuestion, questionCount);
        ApplyGrade(correct, total);
    }

    private void ApplyListRevision(QuizAttemptSummary summary) =>
        ApplyListRevision(
            summary.Status,
            summary.ProgressUpdatedAt,
            summary.CurrentQuestion,
            summary.QuestionCount);

    private void ApplyListRevision(
        QuizAttemptStatus status,
        DateTimeOffset? progressUpdatedAt,
        int? currentQuestion = null,
        int? questionCount = null)
    {
        Status = status;
        ProgressUpdatedAt = progressUpdatedAt;
        CurrentQuestion = currentQuestion;
        QuestionCount = questionCount;
        StatusText = AttemptStatusFormat.FormatText(status, currentQuestion, questionCount);
        StatusTooltipText = AttemptStatusFormat.FormatTooltip(status, currentQuestion, questionCount);
        HasQuestionProgress = AttemptStatusFormat.HasQuestionProgress(
            status,
            currentQuestion,
            questionCount);
        QuestionProgressFill = AttemptStatusFormat.ProgressFill(status, currentQuestion, questionCount);
        QuestionProgressRemainder = AttemptStatusFormat.ProgressRemainder(
            status,
            currentQuestion,
            questionCount);
        OnPropertyChanged(nameof(IsSubmitted));
        OnPropertyChanged(nameof(CurrentQuestion));
        OnPropertyChanged(nameof(QuestionCount));
        var stampText = progressUpdatedAt is DateTimeOffset stamp
            ? stamp.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture)
            : "—";
        SnapshotTimeText = $"Получено: {stampText}";
    }

    private void ApplyGrade(int? correct, int? total)
    {
        ScoreText = correct is int score && total is int max
            ? $"{score} из {max}"
            : "—";
    }

    private void MarkDeleted()
    {
        IsDeleted = true;
        IsStale = true;
        StaleMessage = "Результат удалён.";
        CanRefresh = false;
        _pendingSummary = null;
        RefreshCommand.NotifyCanExecuteChanged();
    }

    private void RecoverFromDeleted(QuizAttemptSummary summary)
    {
        IsDeleted = false;
        _frozen = false;
        var message = summary.Status == QuizAttemptStatus.Submitted
            ? "Попытка отправлена."
            : "Ученик обновил ответы.";
        MarkPending(summary, message);
    }

    private void MarkPending(QuizAttemptSummary summary, string message)
    {
        _pendingSummary = summary;
        IsStale = true;
        StaleMessage = message;
        CanRefresh = true;
        RefreshCommand.NotifyCanExecuteChanged();
    }

    private void ClearStale()
    {
        IsStale = false;
        StaleMessage = string.Empty;
        CanRefresh = false;
        _pendingSummary = null;
    }

    internal async Task ReloadAfterTeacherActionAsync(Guid? promoteQuestionId = null, int? matchingWrong = null)
    {
        if (promoteQuestionId is Guid id)
        {
            if (matchingWrong is int count && count > 0)
            {
                _promoteCounts[id] = count;
            }
            else
            {
                _promoteCounts.Remove(id);
            }
        }

        lock (_revisionGate)
        {
            _frozen = false;
        }

        await LoadSnapshotAsync();
    }

    internal void DismissPromote(Guid questionId) => _promoteCounts.Remove(questionId);

    private AttemptAnswerCommands? BuildCommands()
    {
        if (_actions is null)
        {
            return null;
        }

        return new AttemptAnswerCommands(
            _actions.QuizId,
            AttemptId,
            _actions.OverrideGrade,
            _actions.AcceptKey,
            async (questionId, count) =>
            {
                await ReloadAfterTeacherActionAsync(questionId, count);
                _actions.AfterRegrade?.Invoke();
            },
            async () =>
            {
                await ReloadAfterTeacherActionAsync();
                _actions.AfterRegrade?.Invoke();
            },
            _actions.MergeIntoEditor,
            DismissPromote,
            message => ActionMessage = message);
    }

    public void Dispose()
    {
        _loads.Dispose();
        AttemptImagePreviewCache.ClearPreviews(Items);
        _images.Dispose();
    }

    private void ApplyLoadedRevision(int correct, int total, QuizAttemptSummary? pendingAtStart)
    {
        lock (_revisionGate)
        {
            if (IsDisposed)
            {
                return;
            }

            ApplyGrade(correct, total);
            if (IsDeleted || _pendingSummary != pendingAtStart)
            {
                return;
            }

            if (pendingAtStart is not null)
            {
                ApplyListRevision(pendingAtStart);
            }

            ClearStale();
            if (Status == QuizAttemptStatus.Submitted)
            {
                _frozen = true;
            }
        }
    }

    private List<AttemptAnswerItemViewModel> WrapItems(
        IReadOnlyList<AttemptAnswerReviewItem> items,
        bool submitted,
        PreparedAttemptImages preparedImages)
    {
        var wrapped = new List<AttemptAnswerItemViewModel>(items.Count);
        foreach (var item in items)
        {
            var viewModel = new AttemptAnswerItemViewModel(
                item,
                submitted,
                BuildCommands(),
                preparedImages.TryGet(item.ImageId));
            if (_promoteCounts.TryGetValue(item.QuestionId, out var count))
            {
                viewModel.ApplyPromoteState(count);
            }

            wrapped.Add(viewModel);
        }

        return wrapped;
    }

    private static bool IsNewer(DateTimeOffset? listed, DateTimeOffset? snapshot)
    {
        if (listed is null)
        {
            return false;
        }

        return snapshot is null || listed > snapshot;
    }
}
