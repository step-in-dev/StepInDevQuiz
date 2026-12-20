using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class TypingTextNodeViewModel : LibraryItemNodeViewModel
{
    private bool _showLanguageBadge = true;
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

    public override string BadgeText => _showLanguageBadge ? _languageBadge : string.Empty;

    public override bool HasBadge => _showLanguageBadge;

    public void SetShowLanguageBadge(bool show)
    {
        if (_showLanguageBadge == show)
        {
            return;
        }

        _showLanguageBadge = show;
        OnPropertyChanged(nameof(BadgeText));
        OnPropertyChanged(nameof(HasBadge));
    }

    public void Apply(TypingTextLibraryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        UpdateFolderId(entry.FolderId);
        Language = entry.Language;
        CharCount = entry.CharCount;
        WordCount = entry.WordCount;
        SearchCode = entry.Code;
        CreatedAt = entry.CreatedAt;
        UpdatedAt = entry.UpdatedAt;
        IsReady = entry.IsReady;
        _languageBadge = TypingUiCopy.LanguageBadge(entry.Language);
        DisplayTitle = FormatDisplayTitle(entry.Title);
        TreeTitle = DisplayTitle;
        OnPropertyChanged(nameof(BadgeText));
        OnPropertyChanged(nameof(HasBadge));
        RefreshToolTip();
    }

    public void UpdateFromEditor(TypingTextEditorViewModel editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        var stats = TypingTextNormalizer.ComputeStats(editor.Body);
        Apply(new TypingTextLibraryEntry(
            editor.Id, editor.Title, editor.Language, editor.Code, FolderId,
            stats.CharCount, stats.WordCount, editor.IsReady,
            CreatedAt ?? DateTimeOffset.UtcNow, UpdatedAt));
    }

    public void UpdateCode(string code) => SearchCode = code;

    protected override string FormatDisplayTitle(string title) => TypingText.DisplayTitle(title);

    protected override void RefreshToolTip()
    {
        ToolTipText = LibraryItemFormatting.FormatTypingToolTip(
            DisplayTitle,
            TypingUiCopy.FormatTextStats(CharCount, WordCount),
            IsReady,
            CreatedAt,
            UpdatedAt,
            ToolTipFolderName,
            ToolTipDisplayOffset);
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
        $"{charCount} зн. · {wordCount} слов";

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

    public static string CategoryLabel(TypingCategory category) => category switch
    {
        TypingCategory.General => "Тексты",
        TypingCategory.Informatics => "Информатика",
        TypingCategory.Hard => "Сложные",
        _ => "Разминка"
    };
}
