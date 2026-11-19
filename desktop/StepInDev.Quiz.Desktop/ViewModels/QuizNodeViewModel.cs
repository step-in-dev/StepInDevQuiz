using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class QuizNodeViewModel : LibraryItemNodeViewModel
{
    public QuizNodeViewModel(QuizLibraryEntry entry)
        : base(entry.Id, entry.FolderId, FormatTitle(entry.Title))
    {
        UpdatedAt = entry.UpdatedAt;
        UpdatedAtText = FormatUpdatedAt(entry.UpdatedAt);
    }

    public DateTimeOffset UpdatedAt { get; private set; }

    [ObservableProperty]
    public partial string UpdatedAtText { get; set; }

    public void Apply(QuizLibraryEntry entry)
    {
        FolderId = entry.FolderId;
        UpdatedAt = entry.UpdatedAt;
        DisplayTitle = FormatTitle(entry.Title);
        UpdatedAtText = FormatUpdatedAt(entry.UpdatedAt);
    }

    protected override string FormatDisplayTitle(string title) => FormatTitle(title);

    public static string FormatTitle(string title) =>
        string.IsNullOrWhiteSpace(title) ? "Без названия" : title;

    private static string FormatUpdatedAt(DateTimeOffset updatedAt) =>
        updatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture);
}
