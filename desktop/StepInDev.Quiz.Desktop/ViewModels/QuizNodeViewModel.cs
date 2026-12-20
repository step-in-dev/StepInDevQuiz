using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizNodeViewModel : LibraryItemNodeViewModel
{
    public QuizNodeViewModel(QuizLibraryEntry entry)
        : base(entry.Id, entry.FolderId, FormatTitle(entry.Title))
    {
        UpdatedAt = entry.UpdatedAt;
        CreatedAt = entry.CreatedAt;
        SearchCode = entry.Code;
        Mode = entry.Mode;
        LastAttemptAt = entry.LastAttemptAt;
        IsReady = entry.IsReady;
        RefreshToolTip();
    }

    public QuizMode Mode { get; private set; }

    public DateTimeOffset? LastAttemptAt { get; private set; }

    public override DateTimeOffset? SortActivityAt => LastAttemptAt;

    public override bool IsPracticeMode => Mode == QuizMode.Practice;

    public void UpdateReadiness(bool isReady)
    {
        if (IsReady == isReady)
        {
            return;
        }

        IsReady = isReady;
        RefreshToolTip();
    }

    public void UpdateFromEditor(QuizMode mode, string code)
    {
        if (Mode == mode && SearchCode == code)
        {
            return;
        }

        var modeChanged = Mode != mode;
        Mode = mode;
        SearchCode = code;
        if (modeChanged)
        {
            OnPropertyChanged(nameof(IsPracticeMode));
        }
    }

    /// <returns><see langword="true"/> when the last-attempt timestamp changed.</returns>
    public bool UpdateLastAttemptAt(DateTimeOffset? lastAttemptAt)
    {
        if (LastAttemptAt == lastAttemptAt)
        {
            return false;
        }

        LastAttemptAt = lastAttemptAt;
        RefreshToolTip();
        return true;
    }

    protected override string FormatDisplayTitle(string title) => FormatTitle(title);

    protected override void RefreshToolTip()
    {
        ToolTipText = LibraryItemFormatting.FormatQuizToolTip(
            DisplayTitle, CreatedAt, UpdatedAt, LastAttemptAt, ToolTipFolderName, ToolTipDisplayOffset, IsReady);
    }

    public static string FormatTitle(string title) =>
        string.IsNullOrWhiteSpace(title) ? "Без названия" : title;
}
