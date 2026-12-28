using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record ImportConflictActionOption(PackageImportAction Action, string Label)
{
    public static readonly ImportConflictActionOption AddCopy =
        new(PackageImportAction.AddCopy, "Добавить копией");

    public static readonly ImportConflictActionOption Overwrite =
        new(PackageImportAction.Overwrite, "Заменить");

    public static readonly IReadOnlyList<ImportConflictActionOption> All = [AddCopy, Overwrite];
}

public partial class ImportFolderNodeViewModel : ViewModelBase, IExpandableTreeNode
{
    private readonly ImportPackageViewModel _owner;
    private readonly bool _isExistingEmptyFolder;
    private bool _suppress;

    public ImportFolderNodeViewModel(
        string name,
        ImportPackageViewModel owner,
        bool isExistingEmptyFolder = false)
    {
        Name = name;
        _owner = owner;
        _isExistingEmptyFolder = isExistingEmptyFolder;
        IsChecked = !isExistingEmptyFolder;
    }

    public string Name { get; }

    public ObservableCollection<ImportItemNodeViewModel> Items { get; } = [];

    public bool IsEnabled => Items.Count == 0
        ? !_isExistingEmptyFolder
        : Items.Any(item => item.IsEnabled);

    public bool IsAllIdentical => !IsEnabled;

    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;

    [ObservableProperty]
    public partial bool? IsChecked { get; set; }

    partial void OnIsCheckedChanged(bool? value)
    {
        if (_suppress || value is not bool isChecked)
        {
            return;
        }

        _suppress = true;
        try
        {
            foreach (var item in Items.Where(item => item.IsEnabled))
            {
                item.SetCheckedFromParent(isChecked);
            }
        }
        finally
        {
            _suppress = false;
        }

        _owner.NotifySelectionChanged();
    }

    public void SyncFromChildren()
    {
        if (Items.Count == 0)
        {
            OnPropertyChanged(nameof(IsEnabled));
            OnPropertyChanged(nameof(IsAllIdentical));
            return;
        }

        var enabledItems = Items.Where(item => item.IsEnabled).ToList();
        _suppress = true;
        try
        {
            if (enabledItems.Count == 0)
            {
                IsChecked = false;
            }
            else if (enabledItems.All(item => item.IsChecked))
            {
                IsChecked = true;
            }
            else if (enabledItems.All(item => !item.IsChecked))
            {
                IsChecked = false;
            }
            else
            {
                IsChecked = null;
            }
        }
        finally
        {
            _suppress = false;
        }

        OnPropertyChanged(nameof(IsEnabled));
        OnPropertyChanged(nameof(IsAllIdentical));
    }
}

public partial class ImportItemNodeViewModel : ViewModelBase, IExpandableTreeNode
{
    private readonly ImportPackageViewModel _owner;
    private readonly ImportFolderNodeViewModel? _parent;
    private bool _suppress;

    public ImportItemNodeViewModel(
        ImportPackageItem item,
        ImportPackageViewModel owner,
        ImportFolderNodeViewModel? parent)
    {
        ArgumentNullException.ThrowIfNull(item);
        Index = item.Index;
        Title = item.Title;
        ItemCount = item.ItemCount;
        Status = item.Status;
        OverwriteTargetId = item.OverwriteTargetId;
        TargetHasAttempts = item.TargetHasAttempts;
        _owner = owner;
        _parent = parent;
        IsChecked = item.Status == PackageImportMatchStatus.New;
        SelectedActionOption = ImportConflictActionOption.AddCopy;
    }

    public int Index { get; }

    public string Title { get; }

    public int ItemCount { get; }

    public PackageImportMatchStatus Status { get; }

    public Guid? OverwriteTargetId { get; }

    public bool TargetHasAttempts { get; }

    public string DisplayLabel => $"{Title} ({ItemCount})";

    public bool IsIdentical => Status == PackageImportMatchStatus.Identical;

    public bool IsChanged => Status == PackageImportMatchStatus.Changed;

    public bool IsEnabled => !IsIdentical;

    public bool CanOverwrite => IsChanged && OverwriteTargetId is not null;

    public bool ShowCopyOnlyNote => IsChanged && OverwriteTargetId is null;

    public bool ShowActionSelector => CanOverwrite;

    public IReadOnlyList<ImportConflictActionOption> AvailableActions =>
        CanOverwrite ? ImportConflictActionOption.All : [];

    public bool ShowAttemptsHint =>
        IsChecked
        && CanOverwrite
        && TargetHasAttempts
        && SelectedActionOption.Action == PackageImportAction.Overwrite;

    /// <summary>Unused for items; present so TreeViewItem IsExpanded binding is safe.</summary>
    public bool IsExpanded { get; set; }

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    [ObservableProperty]
    public partial ImportConflictActionOption SelectedActionOption { get; set; }

    partial void OnIsCheckedChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowAttemptsHint));
        if (_suppress)
        {
            return;
        }

        _parent?.SyncFromChildren();
        _owner.NotifySelectionChanged();
    }

    partial void OnSelectedActionOptionChanged(ImportConflictActionOption value)
    {
        OnPropertyChanged(nameof(ShowAttemptsHint));
        if (!_suppress)
        {
            _owner.NotifySelectionChanged();
        }
    }

    public void SetCheckedFromParent(bool value)
    {
        if (!IsEnabled)
        {
            return;
        }

        _suppress = true;
        try
        {
            IsChecked = value;
        }
        finally
        {
            _suppress = false;
        }
    }

    public PackageImportItemChoice ToChoice()
    {
        if (!IsChanged)
        {
            return new PackageImportItemChoice(Index, PackageImportAction.Add);
        }

        if (CanOverwrite && SelectedActionOption.Action == PackageImportAction.Overwrite)
        {
            return new PackageImportItemChoice(Index, PackageImportAction.Overwrite, OverwriteTargetId);
        }

        return new PackageImportItemChoice(Index, PackageImportAction.AddCopy);
    }
}
