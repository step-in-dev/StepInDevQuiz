using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public abstract partial class TypingTreeNodeViewModel : ViewModelBase, IExpandableTreeNode
{
    public abstract string DisplayTitle { get; }

    public virtual string LanguageBadge => string.Empty;

    public virtual bool ShowLanguageBadge => false;

    public virtual bool ShowNotReadyIndicator => false;

    public virtual bool IsReady => true;

    public virtual bool IsFolder => false;

    public virtual bool HasChildren => false;

    public virtual string ToolTipText => DisplayTitle;

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }
}

public sealed partial class TypingFolderNodeViewModel : TypingTreeNodeViewModel
{
    public TypingFolderNodeViewModel(Guid id, string name)
    {
        Id = id;
        Name = name;
        IsExpanded = true;
        Items.CollectionChanged += OnItemsChanged;
    }

    public Guid Id { get; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial int ItemCount { get; set; }

    public ObservableCollection<TypingTreeNodeViewModel> Items { get; } = [];

    public override string DisplayTitle => Name;

    public override bool IsFolder => true;

    public override bool HasChildren => Items.Count > 0;

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        ItemCount = Items.Count;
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

    public TypingLanguage Language { get; private set; }

    public int CharCount { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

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

    public override bool ShowNotReadyIndicator => !_isReady;

    public override string ToolTipText
    {
        get
        {
            var text = $"{DisplayTitle}\nКод: {Code} · {LanguageBadge} · {CharCount} зн.";
            if (!_isReady)
            {
                text += "\nНе готов к прохождению";
            }

            return text + "\nИзменён: " + LibraryItemFormatting.FormatFullDateTime(UpdatedAt);
        }
    }

    public void Apply(TypingTextLibraryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Title = entry.Title;
        _languageBadge = TypingUiCopy.LanguageBadge(entry.Language);
        Code = entry.Code;
        _isReady = entry.IsReady;
        FolderId = entry.FolderId;
        Language = entry.Language;
        CharCount = entry.CharCount;
        CreatedAt = entry.CreatedAt;
        UpdatedAt = entry.UpdatedAt;
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(LanguageBadge));
        OnPropertyChanged(nameof(IsReady));
        OnPropertyChanged(nameof(ShowNotReadyIndicator));
        OnPropertyChanged(nameof(ToolTipText));
    }
}

public sealed partial class TypingBuiltInGroupNodeViewModel : TypingTreeNodeViewModel
{
    public TypingBuiltInGroupNodeViewModel(
        string key,
        string title,
        bool isLanguageGroup,
        bool isExpanded = false)
    {
        Key = key;
        Title = title;
        IsLanguageGroup = isLanguageGroup;
        IsExpanded = isExpanded;
    }

    public string Key { get; }

    public string Title { get; }

    public bool IsLanguageGroup { get; }

    [ObservableProperty]
    public partial int LeafCount { get; set; }

    public ObservableCollection<TypingTreeNodeViewModel> Items { get; } = [];

    public override string DisplayTitle => Title;

    public override bool HasChildren => Items.Count > 0;
}

public sealed partial class TypingBuiltInTextNodeViewModel : TypingTreeNodeViewModel
{
    public TypingBuiltInTextNodeViewModel(BuiltInTypingText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Id = text.Id;
        Title = text.Title;
        Language = text.Language;
        Category = text.Category;
        Code = text.Code;
        Body = text.Body;
        LanguageBadge = TypingUiCopy.LanguageBadge(text.Language);
        var stats = TypingTextNormalizer.ComputeStats(text.Body);
        ToolTipText =
            $"{Title}\nКод: {Code} · {LanguageBadge} · {TypingUiCopy.CategoryLabel(Category)}\n"
            + $"{stats.CharCount} зн. · {stats.WordCount} слов";
    }

    public string Id { get; }

    public string Title { get; }

    public TypingLanguage Language { get; }

    public TypingCategory Category { get; }

    public string Code { get; }

    public string Body { get; }

    public override string LanguageBadge { get; }

    public override string DisplayTitle => Title;

    public override string ToolTipText { get; }
}

internal static class TypingUiCopy
{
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
