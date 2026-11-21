using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizAttemptAnswersViewModel : ViewModelBase
{
    private readonly Func<Guid, CancellationToken, Task<QuizAttemptDetail>> _loadDetail;
    private readonly CancellationToken _cancellationToken;
    private QuizAttemptSummary? _pendingSummary;
    private bool _frozen;

    public QuizAttemptAnswersViewModel(
        QuizAttemptRowViewModel row,
        Func<Guid, CancellationToken, Task<QuizAttemptDetail>> loadDetail,
        CancellationToken cancellationToken = default)
        : this(
            row.Id,
            row.FullName,
            row.Status,
            row.Correct,
            row.Total,
            row.ProgressUpdatedAt,
            loadDetail,
            cancellationToken)
    {
    }

    public QuizAttemptAnswersViewModel(
        Guid attemptId,
        string fullName,
        QuizAttemptStatus status,
        int? correct,
        int? total,
        DateTimeOffset? progressUpdatedAt,
        Func<Guid, CancellationToken, Task<QuizAttemptDetail>> loadDetail,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        ArgumentNullException.ThrowIfNull(loadDetail);
        AttemptId = attemptId;
        FullName = fullName;
        _loadDetail = loadDetail;
        _cancellationToken = cancellationToken;
        Items = [];
        ErrorText = string.Empty;
        StaleMessage = string.Empty;
        ApplySnapshotMeta(status, correct, total, progressUpdatedAt);
    }

    public Guid AttemptId { get; }

    public string FullName { get; }

    public QuizAttemptStatus Status { get; private set; }

    public DateTimeOffset? ProgressUpdatedAt { get; private set; }

    [ObservableProperty]
    public partial string SnapshotTimeText { get; set; } = "—";

    [ObservableProperty]
    public partial string ScoreText { get; set; } = "—";

    [ObservableProperty]
    public partial string StatusText { get; set; } = "В процессе";

    [ObservableProperty]
    public partial IReadOnlyList<AttemptAnswerReviewItem> Items { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial string ErrorText { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLoading))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial bool IsStale { get; set; }

    [ObservableProperty]
    public partial string StaleMessage { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial bool CanRefresh { get; set; }

    public bool HasError => ErrorText.Length > 0;

    public bool ShowLoading => IsLoading;

    public bool IsDeleted { get; private set; }

    public async Task LoadSnapshotAsync()
    {
        IsLoading = true;
        ErrorText = string.Empty;
        var pendingAtStart = _pendingSummary;
        var keepLoadingOnCancel = false;
        try
        {
            var detail = await _loadDetail(AttemptId, _cancellationToken);
            var items = AttemptAnswersReview.Build(detail);
            Items = items;
            if (items.Count == 0)
            {
                ErrorText = "Не удалось загрузить ответы.";
                return;
            }

            if (IsDeleted)
            {
                return;
            }

            if (_pendingSummary != pendingAtStart)
            {
                if (pendingAtStart is not null)
                {
                    ApplySnapshotMeta(
                        pendingAtStart.Status,
                        pendingAtStart.Correct,
                        pendingAtStart.Total,
                        pendingAtStart.ProgressUpdatedAt);
                }

                return;
            }

            if (pendingAtStart is not null)
            {
                ApplySnapshotMeta(
                    pendingAtStart.Status,
                    pendingAtStart.Correct,
                    pendingAtStart.Total,
                    pendingAtStart.ProgressUpdatedAt);
            }

            ClearStale();
            if (Status == QuizAttemptStatus.Submitted)
            {
                _frozen = true;
            }
        }
        catch (OperationCanceledException)
        {
            // Still on screen with an empty body (e.g. Alice while Bob loads).
            keepLoadingOnCancel = Items.Count == 0;
        }
        catch (Exception)
        {
            ErrorText = "Не удалось загрузить ответы.";
        }
        finally
        {
            if (!keepLoadingOnCancel)
            {
                IsLoading = false;
            }
        }
    }

    internal void NotifyListRevision(QuizAttemptSummary? summary)
    {
        if (summary is null)
        {
            MarkDeleted();
            return;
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
        DateTimeOffset? progressUpdatedAt)
    {
        Status = status;
        ProgressUpdatedAt = progressUpdatedAt;
        StatusText = status == QuizAttemptStatus.Submitted ? "Отправлено" : "В процессе";
        ScoreText = correct is int score && total is int max
            ? $"{score} из {max}"
            : "—";
        SnapshotTimeText = progressUpdatedAt is DateTimeOffset stamp
            ? $"Снимок: {stamp.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture)}"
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

    private static bool IsNewer(DateTimeOffset? listed, DateTimeOffset? snapshot)
    {
        if (listed is null)
        {
            return false;
        }

        return snapshot is null || listed > snapshot;
    }
}
