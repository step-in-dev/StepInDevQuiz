using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizErrorAnalysisViewModel : ViewModelBase
{
    public const string NoSubmittedAttemptsMessage = "Пока нет сданных попыток.";

    private readonly Action<Guid> _discussQuestion;
    private QuizAnalyticsReport? _report;

    public QuizErrorAnalysisViewModel(Action<Guid> discussQuestion)
    {
        _discussQuestion = discussQuestion;
        EmptyMessage = NoSubmittedAttemptsMessage;
    }

    public ObservableCollection<QuestionAnalyticsRowViewModel> Questions { get; } = [];

    [ObservableProperty]
    public partial string SummaryText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string EmptyMessage { get; set; }

    [ObservableProperty]
    public partial bool HasQuestions { get; set; }

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial bool SortHardestFirst { get; set; }

    public void Reset()
    {
        _report = null;
        Questions.Clear();
        HasQuestions = false;
        IsLoading = false;
        SummaryText = string.Empty;
        EmptyMessage = NoSubmittedAttemptsMessage;
    }

    public void ShowNoSubmittedAttempts() => Reset();

    public void ShowError(string message)
    {
        _report = null;
        Questions.Clear();
        HasQuestions = false;
        IsLoading = false;
        SummaryText = string.Empty;
        EmptyMessage = message;
    }

    public void ApplyReport(QuizAnalyticsReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        _report = report;
        IsLoading = false;
        SummaryText = string.Create(
            CultureInfo.CurrentCulture,
            $"По {report.SubmittedAttempts} сданным попыткам");
        EmptyMessage = report.Questions.Count == 0
            ? NoSubmittedAttemptsMessage
            : string.Empty;
        RebuildRows();
    }

    [RelayCommand]
    private void ToggleSort() => SortHardestFirst = !SortHardestFirst;

    partial void OnSortHardestFirstChanged(bool value) => RebuildRows();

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
}
