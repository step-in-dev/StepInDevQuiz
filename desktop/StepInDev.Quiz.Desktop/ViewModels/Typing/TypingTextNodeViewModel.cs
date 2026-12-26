using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class TypingTextNodeViewModel : LibraryItemNodeViewModel
{
    private string _languageBadge = "RU";

    public TypingTextNodeViewModel(TypingTextLibraryEntry entry)
        : base(entry.Id, entry.FolderId, TypingText.DisplayTitle(entry.Title))
    {
        ArgumentNullException.ThrowIfNull(entry);
        Apply(entry);
    }

    public TypingLanguage Language { get; private set; }

    public int CharCount { get; private set; }

    public int WordCount { get; private set; }

    public bool IsReady { get; private set; } = true;

    public TypingMode Mode { get; private set; } = TypingMode.Practice;

    public bool AllowHints { get; private set; }

    public DateTimeOffset? LastAttemptAt { get; private set; }

    public override bool IsPracticeMode => Mode == TypingMode.Practice;

    public override DateTimeOffset? SortActivityAt => LastAttemptAt;

    public override bool IsNotReady => !IsReady;

    public override string BadgeText => _languageBadge;

    public override bool HasBadge => true;

    public void Apply(TypingTextLibraryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        UpdateFolderId(entry.FolderId);
        Language = entry.Language;
        CharCount = entry.CharCount;
        WordCount = entry.WordCount;
        IsReady = entry.IsReady;
        Mode = entry.Mode;
        AllowHints = entry.AllowHints;
        LastAttemptAt = entry.LastAttemptAt;
        SearchCode = entry.Code;
        CreatedAt = entry.CreatedAt;
        UpdatedAt = entry.UpdatedAt;
        _languageBadge = TypingUiCopy.LanguageBadge(entry.Language);
        DisplayTitle = FormatDisplayTitle(entry.Title);
        TreeTitle = DisplayTitle;
        OnPropertyChanged(nameof(BadgeText));
        OnPropertyChanged(nameof(IsNotReady));
        OnPropertyChanged(nameof(IsPracticeMode));
        RefreshToolTip();
    }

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

    public void UpdateFromEditor(TypingTextEditorViewModel editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        var stats = TypingTextNormalizer.ComputeStats(editor.Body);
        Apply(new TypingTextLibraryEntry(
            editor.Id, editor.Title, editor.Language, editor.Code, FolderId,
            stats.CharCount, stats.WordCount, editor.IsReady,
            CreatedAt ?? DateTimeOffset.UtcNow, UpdatedAt,
            editor.Mode, editor.AllowHints, LastAttemptAt));
    }

    public void UpdateCode(string code) => SearchCode = code;

    protected override string FormatDisplayTitle(string title) => TypingText.DisplayTitle(title);

    protected override void RefreshToolTip()
    {
        ToolTipText = IsReady
            ? LibraryItemFormatting.FormatTypingToolTip(
                DisplayTitle,
                TypingUiCopy.FormatTextStats(CharCount, WordCount),
                CreatedAt,
                UpdatedAt,
                LastAttemptAt,
                ToolTipFolderName,
                ToolTipDisplayOffset)
            : LibraryItemFormatting.FormatTypingToolTip(
                DisplayTitle,
                TypingUiCopy.FormatTextStats(CharCount, WordCount),
                CreatedAt,
                UpdatedAt,
                ToolTipFolderName,
                ToolTipDisplayOffset,
                isReady: false);
    }
}

public sealed class TypingBuiltInItemNodeViewModel : LibraryBuiltInItemNodeViewModel
{
    public TypingBuiltInItemNodeViewModel(BuiltInTypingText text)
        : base(text.Id, text.Title, FormatToolTip(text))
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
    }

    public BuiltInTypingText Text { get; }

    public string Title => Text.Title;

    public TypingLanguage Language => Text.Language;

    public string Body => Text.Body;

    private static string FormatToolTip(BuiltInTypingText text)
    {
        var stats = TypingTextNormalizer.ComputeStats(text.Body);
        return $"{text.Title}\n{TypingUiCopy.FormatTextStats(stats.CharCount, stats.WordCount)}";
    }
}

internal static class TypingUiCopy
{
    public static string FormatTextStats(int charCount, int wordCount) =>
        $"{charCount} зн. · {wordCount} {RussianCopy.Plural(wordCount, "слово", "слова", "слов")}";

    public static string LanguageBadge(TypingLanguage language) => language switch
    {
        TypingLanguage.En => "EN",
        TypingLanguage.Be => "BE",
        _ => "RU"
    };

    public static string LanguageDisplayName(TypingLanguage language) => language switch
    {
        TypingLanguage.En => "English",
        TypingLanguage.Be => "Беларуская",
        _ => "Русский"
    };
}
