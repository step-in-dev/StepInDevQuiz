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
        QuestionCount = entry.QuestionCount;
        AttemptCount = entry.AttemptCount;
        LastAttemptAt = entry.LastAttemptAt;
        RefreshMetadataText();
    }

    public QuizMode Mode { get; private set; }

    public int QuestionCount { get; private set; }

    public int AttemptCount { get; private set; }

    public DateTimeOffset? LastAttemptAt { get; private set; }

    public override DateTimeOffset? SortActivityAt => LastAttemptAt;

    public override bool IsPracticeMode => Mode == QuizMode.Practice;

    public void UpdateFromEditor(QuizMode mode, int questionCount, string code)
    {
        if (Mode == mode && QuestionCount == questionCount && SearchCode == code)
        {
            return;
        }

        var modeChanged = Mode != mode;
        Mode = mode;
        QuestionCount = questionCount;
        SearchCode = code;
        if (modeChanged)
        {
            OnPropertyChanged(nameof(IsPracticeMode));
        }

        RefreshMetadataText();
    }

    /// <returns><see langword="true"/> when the stats changed.</returns>
    public bool UpdateAttemptStats(int attemptCount, DateTimeOffset? lastAttemptAt)
    {
        if (AttemptCount == attemptCount && LastAttemptAt == lastAttemptAt)
        {
            return false;
        }

        AttemptCount = attemptCount;
        LastAttemptAt = lastAttemptAt;
        RefreshMetadataText();
        return true;
    }

    public void MarkUpdated(DateTimeOffset updatedAt)
    {
        UpdatedAt = updatedAt;
        RefreshMetadataText();
    }

    protected override string FormatDisplayTitle(string title) => FormatTitle(title);

    protected override void RefreshMetadataText()
    {
        SubtitleText = LibraryItemFormatting.FormatQuizSubtitle(
            Mode, UpdatedAt, LastAttemptAt, QuestionCount, AttemptCount, DateTimeOffset.Now);
        ToolTipText = LibraryItemFormatting.FormatQuizToolTip(
            DisplayTitle, Mode, CreatedAt, UpdatedAt, LastAttemptAt, QuestionCount, AttemptCount, SearchCode);
    }

    public static string FormatTitle(string title) =>
        string.IsNullOrWhiteSpace(title) ? "Без названия" : title;
}
