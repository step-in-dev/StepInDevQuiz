using System.Globalization;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class QuizAttemptRowViewModel : ViewModelBase
{
    private readonly Func<Guid, CancellationToken, Task<QuizAttemptDetail>>? _loadDetail;
    private readonly Func<MarkScaleContent?>? _markScale;
    private int _detailLoadGeneration;
    private bool _detailLoaded;

    public QuizAttemptRowViewModel(
        QuizAttemptSummary summary,
        Func<Guid, CancellationToken, Task<QuizAttemptDetail>>? loadDetail = null,
        Func<MarkScaleContent?>? markScale = null)
    {
        ArgumentNullException.ThrowIfNull(summary);
        Id = summary.Id;
        FullName = summary.FullName;
        Status = summary.Status;
        OpenedAt = summary.OpenedAt;
        SubmittedAt = summary.SubmittedAt;
        Correct = summary.Correct;
        Total = summary.Total;
        FocusLossCount = summary.FocusLossCount;
        ClientIpAddress = summary.ClientIpAddress;
        _loadDetail = loadDetail;
        _markScale = markScale;
        DetailText = string.Empty;
    }

    public Guid Id { get; }

    public string FullName { get; }

    public QuizAttemptStatus Status { get; }

    public DateTimeOffset OpenedAt { get; }

    public DateTimeOffset? SubmittedAt { get; }

    public int? Correct { get; private set; }

    public int? Total { get; private set; }

    public int? FocusLossCount { get; private set; }

    public string? ClientIpAddress { get; }

    [ObservableProperty]
    public partial string DetailText { get; set; }

    /// <summary>
    /// Odd rows (1-based index 2, 4, …) get a light stripe for readability.
    /// </summary>
    [ObservableProperty]
    public partial bool IsAlternateRow { get; set; }

    public bool Matches(QuizAttemptSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        return Id == summary.Id
            && FullName == summary.FullName
            && Status == summary.Status
            && OpenedAt == summary.OpenedAt
            && SubmittedAt == summary.SubmittedAt
            && Correct == summary.Correct
            && Total == summary.Total
            && FocusLossCount == summary.FocusLossCount
            && ClientIpAddress == summary.ClientIpAddress;
    }

    /// <summary>
    /// Applies a live score/focus-loss update onto this row while it stays opened.
    /// Returns <see langword="false"/> when identity or status changed and the row must be replaced.
    /// </summary>
    public bool TryApplyOpenedProgress(QuizAttemptSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        if (Status != QuizAttemptStatus.Opened
            || summary.Status != QuizAttemptStatus.Opened
            || Id != summary.Id
            || FullName != summary.FullName
            || OpenedAt != summary.OpenedAt
            || SubmittedAt != summary.SubmittedAt
            || ClientIpAddress != summary.ClientIpAddress)
        {
            return false;
        }

        if (Correct == summary.Correct
            && Total == summary.Total
            && FocusLossCount == summary.FocusLossCount)
        {
            return true;
        }

        Correct = summary.Correct;
        Total = summary.Total;
        FocusLossCount = summary.FocusLossCount;
        OnPropertyChanged(nameof(Correct));
        OnPropertyChanged(nameof(Total));
        OnPropertyChanged(nameof(FocusLossCount));
        OnPropertyChanged(nameof(ScoreText));
        OnPropertyChanged(nameof(Percentage));
        OnPropertyChanged(nameof(PercentageText));
        OnPropertyChanged(nameof(MarkText));
        OnPropertyChanged(nameof(FocusLossText));
        OnPropertyChanged(nameof(CanExpand));

        if (IsExpanded && CanExpand)
        {
            _detailLoaded = false;
            _ = EnsureDetailLoadedAsync(showLoading: false);
        }

        return true;
    }

    public string StatusText =>
        Status == QuizAttemptStatus.Submitted
            ? "Отправлено"
            : "В процессе";

    public string OpenedAtText =>
        OpenedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture);

    public string SubmittedAtText =>
        SubmittedAt?.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture)
        ?? "—";

    public string ScoreText =>
        Correct is int correct && Total is int total
            ? $"{correct} из {total}"
            : "—";

    public int? Percentage =>
        Correct is int correct && Total is int total && total > 0
            ? (int)Math.Round((double)correct / total * 100, MidpointRounding.AwayFromZero)
            : null;

    public string PercentageText =>
        Percentage is int pct ? $"{pct}%" : "—";

    public string MarkText
    {
        get
        {
            if (Percentage is not int pct || _markScale is null)
            {
                return "—";
            }

            var scale = _markScale();
            if (scale is null)
            {
                return "—";
            }

            return scale.Resolve(pct) ?? "—";
        }
    }

    public void NotifyMarkScaleChanged() => OnPropertyChanged(nameof(MarkText));

    public string FocusLossText =>
        FocusLossCount is int count
            ? count.ToString(CultureInfo.CurrentCulture)
            : "—";

    public string ClientIpText =>
        string.IsNullOrWhiteSpace(ClientIpAddress) ? "—" : ClientIpAddress;

    public string DisplayTimeText =>
        (SubmittedAt ?? OpenedAt).ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture);

    public string TimeTooltipText
    {
        get
        {
            var opened = $"Открыт: {OpenedAtText}";
            return SubmittedAt is null
                ? opened
                : $"{opened}{Environment.NewLine}Отправлен: {SubmittedAtText}";
        }
    }

    public bool HasDetail => DetailText.Length > 0;

    public bool CanExpand => Correct is not null && Total is not null;

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [RelayCommand]
    private void ToggleExpanded()
    {
        if (!CanExpand)
        {
            return;
        }

        IsExpanded = !IsExpanded;
    }

    partial void OnIsExpandedChanged(bool value)
    {
        if (value)
        {
            _ = EnsureDetailLoadedAsync();
        }
    }

    private Task EnsureDetailLoadedAsync() => EnsureDetailLoadedAsync(showLoading: true);

    private async Task EnsureDetailLoadedAsync(bool showLoading)
    {
        if (_detailLoaded || _loadDetail is null || !CanExpand)
        {
            return;
        }

        var generation = Interlocked.Increment(ref _detailLoadGeneration);
        if (showLoading)
        {
            DetailText = "Загрузка…";
            OnPropertyChanged(nameof(HasDetail));
        }

        try
        {
            var detail = await _loadDetail(Id, CancellationToken.None);
            if (generation != _detailLoadGeneration)
            {
                return;
            }

            var text = BuildDetailText(detail);
            if (text.Length == 0)
            {
                DetailText = "Не удалось загрузить ответы.";
                _detailLoaded = false;
            }
            else
            {
                DetailText = text;
                _detailLoaded = true;
            }

            OnPropertyChanged(nameof(HasDetail));
        }
        catch (OperationCanceledException)
        {
            // panel disposed / request cancelled
        }
        catch (Exception)
        {
            if (generation != _detailLoadGeneration)
            {
                return;
            }

            DetailText = "Не удалось загрузить ответы.";
            _detailLoaded = false;
            OnPropertyChanged(nameof(HasDetail));
        }
    }

    internal void CancelDetailLoads() =>
        Interlocked.Increment(ref _detailLoadGeneration);

    private static string BuildDetailText(QuizAttemptDetail detail)
    {
        if (string.IsNullOrWhiteSpace(detail.AnswersJson)
            || string.IsNullOrWhiteSpace(detail.QuizSnapshotJson)
            || string.IsNullOrWhiteSpace(detail.GradeJson))
        {
            return string.Empty;
        }

        try
        {
            var snapshot = JsonSerializer.Deserialize(detail.QuizSnapshotJson, QuizSnapshotJsonContext.Default.QuizSnapshot)
                ?.WithNormalizedQuestionPoints();
            var submission = JsonSerializer.Deserialize(detail.AnswersJson, QuizSnapshotJsonContext.Default.QuizSubmission);
            var grade = JsonSerializer.Deserialize(detail.GradeJson, QuizSnapshotJsonContext.Default.QuizGrade);
            if (snapshot is null || submission is null || grade is null)
            {
                return string.Empty;
            }

            var answersByQuestion = submission.Answers.ToDictionary(answer => answer.QuestionId);
            var gradesByQuestion = grade.Questions.ToDictionary(item => item.QuestionId);
            var builder = new StringBuilder();
            var number = 1;
            foreach (var question in snapshot.Questions)
            {
                answersByQuestion.TryGetValue(question.Id, out var answer);
                gradesByQuestion.TryGetValue(question.Id, out var questionGrade);
                var mark = questionGrade?.IsCorrect == true ? "верно" : "неверно";
                builder.Append(CultureInfo.CurrentCulture, $"{number}. {Truncate(question.Prompt, 120)} — {mark}");
                builder.AppendLine();
                builder.Append(CultureInfo.CurrentCulture, $"   Ответ: {FormatAnswer(question, answer)}");
                builder.AppendLine();
                number++;
            }

            return builder.ToString().TrimEnd();
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }

    private static string FormatAnswer(QuizSnapshotQuestion question, SubmittedAnswer? answer)
    {
        if (answer is null)
        {
            return "—";
        }

        if (question.Type == QuestionType.OpenText)
        {
            return string.IsNullOrWhiteSpace(answer.Text) ? "—" : answer.Text.Trim();
        }

        if (answer.ChoiceIds is null || answer.ChoiceIds.Count == 0)
        {
            return "—";
        }

        var byId = question.Choices.ToDictionary(choice => choice.Id);
        var parts = new List<string>();
        foreach (var choiceId in answer.ChoiceIds)
        {
            if (byId.TryGetValue(choiceId, out var choice))
            {
                parts.Add(string.IsNullOrWhiteSpace(choice.Match)
                    ? choice.Text
                    : $"{choice.Text} → {choice.Match}");
            }
            else
            {
                parts.Add(choiceId.ToString());
            }
        }

        // One pair/choice per line so long matching answers stay readable when wrapped.
        return parts.Count == 0
            ? "—"
            : string.Join(Environment.NewLine + "      ", parts);
    }

    private static string Truncate(string value, int maxLength)
    {
        var trimmed = value.Replace('\n', ' ').Trim();
        if (trimmed.Length <= maxLength)
        {
            return trimmed;
        }

        return trimmed[..(maxLength - 1)] + "…";
    }
}
