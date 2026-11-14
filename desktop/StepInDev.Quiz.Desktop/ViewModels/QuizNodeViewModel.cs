using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class QuizNodeViewModel : ViewModelBase, IExpandableTreeNode
{
    public QuizNodeViewModel(QuizLibraryEntry entry)
    {
        Id = entry.Id;
        FolderId = entry.FolderId;
        UpdatedAt = entry.UpdatedAt;
        DisplayTitle = FormatTitle(entry.Title);
        UpdatedAtText = FormatUpdatedAt(entry.UpdatedAt);
    }

    public Guid Id { get; }

    public Guid? FolderId { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    [ObservableProperty]
    public partial string DisplayTitle { get; set; }

    [ObservableProperty]
    public partial string UpdatedAtText { get; set; }

    /// <summary>Unused for quizzes; present so TreeViewItem IsExpanded binding is safe.</summary>
    public bool IsExpanded { get; set; }

    public void Apply(QuizLibraryEntry entry)
    {
        FolderId = entry.FolderId;
        UpdatedAt = entry.UpdatedAt;
        DisplayTitle = FormatTitle(entry.Title);
        UpdatedAtText = FormatUpdatedAt(entry.UpdatedAt);
    }

    public void UpdateTitle(string title)
    {
        DisplayTitle = FormatTitle(title);
    }

    public static string FormatTitle(string title) =>
        string.IsNullOrWhiteSpace(title) ? "Без названия" : title;

    private static string FormatUpdatedAt(DateTimeOffset updatedAt) =>
        updatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture);
}
