using System.Globalization;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed class QuizListItemViewModel : ViewModelBase
{
    public QuizListItemViewModel(QuizSummary summary)
    {
        Id = summary.Id;
        DisplayTitle = string.IsNullOrWhiteSpace(summary.Title) ? "Без названия" : summary.Title;
        UpdatedAtText = summary.UpdatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture);
    }

    public Guid Id { get; }

    public string DisplayTitle { get; }

    public string UpdatedAtText { get; }
}
