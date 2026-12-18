using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizErrorAnalysisViewModel : ViewModelBase
{
    public const string NoSubmittedAttemptsMessage = "Пока нет завершённых попыток.";

    public const string NoQuestionsInReportMessage = "В отчёте нет вопросов.";

    public const string LoadingMessage = "Загрузка…";

    private readonly Action<Guid> _discussQuestion;
    private readonly Func<Guid, Guid?, CancellationToken, Task<QuizAnalyticsReport>>? _loadReport;
    private readonly CancellationToken _lifetime;
    private readonly object _gate = new();
    private QuizAnalyticsReport? _report;
    private Guid? _quizId;
    private AnalyticsRevision _currentRevision;
    private AnalyticsRevision? _loadedRevision;
    private int _loadGeneration;
    private int _contentStamp;
    private bool _visible;

    public QuizErrorAnalysisViewModel(Action<Guid> discussQuestion)
        : this(discussQuestion, loadReport: null)
    {
    }

    public QuizErrorAnalysisViewModel(
        Action<Guid> discussQuestion,
        Func<Guid, Guid?, CancellationToken, Task<QuizAnalyticsReport>>? loadReport,
        CancellationToken lifetime = default)
    {
        _discussQuestion = discussQuestion;
        _loadReport = loadReport;
        _lifetime = lifetime;
        EmptyMessage = NoSubmittedAttemptsMessage;
    }

    public ObservableCollection<QuestionAnalyticsRowViewModel> Questions { get; } = [];

    [ObservableProperty]
    public partial string SummaryText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string EmptyMessage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLoading))]
    [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
    public partial bool HasQuestions { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLoading))]
    [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
    [NotifyCanExecuteChangedFor(nameof(RetryCommand))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RetryCommand))]
    public partial bool HasError { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortOrderText))]
    public partial bool SortHardestFirst { get; set; }

    public string SortOrderText => SortHardestFirst ? "Сначала сложные" : "По порядку";

    public bool ShowLoading => IsLoading && !HasQuestions;

    public bool ShowEmptyState => !HasQuestions && !IsLoading;

    public void Reset(bool pendingLoad = false)
    {
        lock (_gate)
        {
            _quizId = null;
            _currentRevision = default;
            _loadedRevision = null;
            _contentStamp = 0;
            Interlocked.Increment(ref _loadGeneration);
        }

        ClearUi(pendingLoad ? string.Empty : NoSubmittedAttemptsMessage);
        if (pendingLoad)
        {
            IsLoading = true;
        }
    }

    public void ShowNoSubmittedAttempts() => ClearUi(NoSubmittedAttemptsMessage);

    public void ShowError(string message)
    {
        _report = null;
        Questions.Clear();
        HasQuestions = false;
        IsLoading = false;
        HasError = true;
        SummaryText = string.Empty;
        EmptyMessage = message;
    }

    public void ApplyReport(QuizAnalyticsReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (report.SubmittedAttempts == 0)
        {
            ShowNoSubmittedAttempts();
            return;
        }

        _report = report;
        IsLoading = false;
        HasError = false;
        SummaryText = RussianCopy.SubmittedAttemptsSample(report.SubmittedAttempts);
        EmptyMessage = report.Questions.Count == 0
            ? NoQuestionsInReportMessage
            : string.Empty;
        RebuildRows();
    }

    public void SetVisible(bool visible)
    {
        lock (_gate)
        {
            _visible = visible;
        }

        if (visible)
        {
            _ = RefreshAsync();
        }
    }

    public void NotifyRevision(
        Guid quizId,
        int submittedCount,
        DateTimeOffset? latest,
        Guid? runId = null)
    {
        lock (_gate)
        {
            _quizId = quizId;
            _currentRevision = new AnalyticsRevision(submittedCount, latest, _contentStamp, runId);
        }

        _ = RefreshAsync();
    }

    public void NotifyContentChanged()
    {
        lock (_gate)
        {
            _contentStamp++;
            _currentRevision = _currentRevision with { ContentStamp = _contentStamp };
            _loadedRevision = null;
        }

        _ = RefreshAsync();
    }

    [RelayCommand]
    private void SortByOrder() => SortHardestFirst = false;

    [RelayCommand]
    private void SortByHardest() => SortHardestFirst = true;

    private bool CanRetry() => HasError && !IsLoading;

    [RelayCommand(CanExecute = nameof(CanRetry))]
    private Task RetryAsync() => RefreshAsync(force: true);

    partial void OnSortHardestFirstChanged(bool value) => RebuildRows();

    private async Task RefreshAsync(bool force = false)
    {
        Guid quizId;
        AnalyticsRevision revision;
        int generation;
        lock (_gate)
        {
            if (!_visible || _loadReport is null || _quizId is not Guid currentQuizId)
            {
                return;
            }

            quizId = currentQuizId;
            revision = _currentRevision;
            if (!force && _loadedRevision == revision)
            {
                return;
            }

            generation = Interlocked.Increment(ref _loadGeneration);
            if (revision.Count > 0)
            {
                IsLoading = true;
            }
        }

        if (revision.Count == 0)
        {
            ShowNoSubmittedAttempts();
            lock (_gate)
            {
                if (generation == _loadGeneration)
                {
                    _loadedRevision = revision;
                }
            }

            return;
        }

        try
        {
            var report = await _loadReport(quizId, revision.RunId, _lifetime);
            lock (_gate)
            {
                if (generation != _loadGeneration)
                {
                    return;
                }

                ApplyReport(report);
                _loadedRevision = revision;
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
                if (generation != _loadGeneration)
                {
                    return;
                }

                ShowError($"Не удалось загрузить разбор ошибок: {FormatExceptionDetail(ex)}");
            }
        }
        finally
        {
            lock (_gate)
            {
                if (generation == _loadGeneration)
                {
                    IsLoading = false;
                }
            }
        }
    }

    private void ClearUi(string emptyMessage)
    {
        _report = null;
        Questions.Clear();
        HasQuestions = false;
        IsLoading = false;
        HasError = false;
        SummaryText = string.Empty;
        EmptyMessage = emptyMessage;
    }

    private void RebuildRows()
    {
        Questions.Clear();
        if (_report is null)
        {
            HasQuestions = false;
            return;
        }

        var questions = SortHardestFirst
            ? _report.Questions
                .OrderBy(question => question.CorrectPercent)
                .ThenByDescending(question => question.WrongCount)
                .ThenBy(question => question.Number)
            : _report.Questions.OrderBy(question => question.Number);

        foreach (var question in questions)
        {
            Questions.Add(new QuestionAnalyticsRowViewModel(question, _discussQuestion));
        }

        HasQuestions = Questions.Count > 0;
    }

    private static string FormatExceptionDetail(Exception ex) =>
        string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message.Trim();

    private readonly record struct AnalyticsRevision(
        int Count,
        DateTimeOffset? Latest,
        int ContentStamp = 0,
        Guid? RunId = null);
}
