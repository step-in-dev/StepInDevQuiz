using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public abstract partial class TypingTreeNodeViewModel : ViewModelBase
{
    public abstract string DisplayTitle { get; }

    public virtual string LanguageBadge => string.Empty;

    public virtual bool ShowLanguageBadge => false;

    public virtual bool ShowReadyDot => false;

    public virtual bool ShowNotReadyDot => false;

    public virtual bool IsReady => true;

    public virtual bool IsHeader => false;

    public virtual bool IsSectionHeader => false;

    public virtual bool IsGroupHeader => false;

    public virtual bool IsItem => !IsHeader;

    public virtual bool IsFolder => false;
}

public sealed partial class TypingSectionNodeViewModel : TypingTreeNodeViewModel
{
    public TypingSectionNodeViewModel(string title)
    {
        Title = title;
    }

    public string Title { get; }

    public override string DisplayTitle => Title;

    public override bool IsHeader => true;

    public override bool IsSectionHeader => true;
}

public sealed partial class TypingFolderNodeViewModel : TypingTreeNodeViewModel
{
    public TypingFolderNodeViewModel(Guid id, string name)
    {
        Id = id;
        Name = name;
    }

    public Guid Id { get; }

    [ObservableProperty]
    public partial string Name { get; set; }

    public override string DisplayTitle => Name;

    public override bool IsFolder => true;
}

public sealed partial class TypingCustomTextNodeViewModel : TypingTreeNodeViewModel
{
    public TypingCustomTextNodeViewModel(TypingTextLibraryEntry entry, bool showLanguageBadge = true)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Id = entry.Id;
        FolderId = entry.FolderId;
        _showLanguageBadge = showLanguageBadge;
        Apply(entry);
    }

    public Guid Id { get; }

    public Guid? FolderId { get; private set; }

    [ObservableProperty]
    public partial string Title { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Code { get; set; } = string.Empty;

    private string _languageBadge = "RU";
    private bool _isReady;
    private readonly bool _showLanguageBadge;

    public override string LanguageBadge => _languageBadge;

    public override bool IsReady => _isReady;

    public override string DisplayTitle => TypingText.DisplayTitle(Title);

    public override bool ShowLanguageBadge => _showLanguageBadge;

    public override bool ShowReadyDot => _isReady;

    public override bool ShowNotReadyDot => !_isReady;

    public void Apply(TypingTextLibraryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Title = entry.Title;
        _languageBadge = TypingUiCopy.LanguageBadge(entry.Language);
        Code = entry.Code;
        _isReady = entry.IsReady;
        FolderId = entry.FolderId;
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(LanguageBadge));
        OnPropertyChanged(nameof(IsReady));
        OnPropertyChanged(nameof(ShowReadyDot));
        OnPropertyChanged(nameof(ShowNotReadyDot));
    }
}

public sealed partial class TypingBuiltInGroupNodeViewModel : TypingTreeNodeViewModel
{
    public TypingBuiltInGroupNodeViewModel(string title)
    {
        Title = title;
    }

    public string Title { get; }

    public override string DisplayTitle => Title;

    public override bool IsHeader => true;

    public override bool IsGroupHeader => true;
}

public sealed partial class TypingBuiltInTextNodeViewModel : TypingTreeNodeViewModel
{
    public TypingBuiltInTextNodeViewModel(BuiltInTypingText text, bool showLanguageBadge = true)
    {
        ArgumentNullException.ThrowIfNull(text);
        Id = text.Id;
        Title = text.Title;
        Language = text.Language;
        Category = text.Category;
        Code = text.Code;
        Body = text.Body;
        LanguageBadge = TypingUiCopy.LanguageBadge(text.Language);
        ShowLanguageBadge = showLanguageBadge;
    }

    public string Id { get; }

    public string Title { get; }

    public TypingLanguage Language { get; }

    public TypingCategory Category { get; }

    public string Code { get; }

    public string Body { get; }

    public override string LanguageBadge { get; }

    public override string DisplayTitle => Title;

    public override bool ShowLanguageBadge { get; }
}

internal static class TypingUiCopy
{
    public static string LanguageBadge(TypingLanguage language) => language switch
    {
        TypingLanguage.En => "EN",
        TypingLanguage.Be => "BE",
        _ => "RU"
    };

    public static string LanguageLabel(TypingLanguage language) => language switch
    {
        TypingLanguage.En => "English (EN)",
        TypingLanguage.Be => "Беларуская (BE)",
        _ => "Русский (RU)"
    };

    public static string CategoryLabel(TypingCategory category) => category switch
    {
        TypingCategory.General => "Тексты",
        TypingCategory.Informatics => "Информатика",
        TypingCategory.Hard => "Сложные",
        _ => "Разминка"
    };
}
