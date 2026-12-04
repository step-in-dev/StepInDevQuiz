using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record ImportPackageItem(int Index, string Title, int ItemCount, string? FolderName);

public sealed record ImportPackageSelection(IReadOnlyList<int> ItemIndexes, IReadOnlyList<string> FolderNames);

public partial class ImportPackageViewModel : ViewModelBase
{
    public ImportPackageViewModel(
        string windowTitle,
        string headerText,
        IReadOnlyList<string>? folders,
        IReadOnlyList<ImportPackageItem> items)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(windowTitle);
        ArgumentException.ThrowIfNullOrWhiteSpace(headerText);
        ArgumentNullException.ThrowIfNull(items);
        WindowTitle = windowTitle;
        HeaderText = headerText;
        BuildTree(folders ?? [], items);
    }

    public string WindowTitle { get; }

    public string HeaderText { get; }

    public ObservableCollection<ViewModelBase> Roots { get; } = [];

    public Action<ImportPackageSelection?>? CloseRequested { get; set; }

    public ImportPackageSelection BuildSelection()
    {
        var itemIndexes = new List<int>();
        var emptyFolderNames = new List<string>();

        foreach (var root in Roots)
        {
            switch (root)
            {
                case ImportItemNodeViewModel item when item.IsChecked:
                    itemIndexes.Add(item.Index);
                    break;
                case ImportFolderNodeViewModel folder:
                    if (folder.Items.Count == 0)
                    {
                        if (folder.IsChecked)
                        {
                            emptyFolderNames.Add(folder.Name);
                        }

                        break;
                    }

                    foreach (var nested in folder.Items.Where(node => node.IsChecked))
                    {
                        itemIndexes.Add(nested.Index);
                    }

                    break;
            }
        }

        return new ImportPackageSelection(itemIndexes, emptyFolderNames);
    }

    [RelayCommand(CanExecute = nameof(CanImport))]
    private void Import()
    {
        CloseRequested?.Invoke(BuildSelection());
    }

    [RelayCommand]
    private void Cancel()
    {
        CloseRequested?.Invoke(null);
    }

    private bool CanImport()
    {
        var selection = BuildSelection();
        return selection.ItemIndexes.Count > 0 || selection.FolderNames.Count > 0;
    }

    internal void NotifySelectionChanged() => ImportCommand.NotifyCanExecuteChanged();

    private void BuildTree(IReadOnlyList<string> folders, IReadOnlyList<ImportPackageItem> items)
    {
        var folderNames = folders
            .Select(name => name?.Trim() ?? string.Empty)
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var itemsByFolder = new Dictionary<string, List<ImportPackageItem>>(StringComparer.Ordinal);
        var rootItems = new List<ImportPackageItem>();

        foreach (var item in items)
        {
            var folderName = item.FolderName?.Trim() ?? string.Empty;
            if (folderName.Length == 0)
            {
                rootItems.Add(item);
                continue;
            }

            if (!itemsByFolder.TryGetValue(folderName, out var list))
            {
                list = [];
                itemsByFolder[folderName] = list;
            }

            list.Add(item);
        }

        foreach (var folderName in folderNames.Union(itemsByFolder.Keys, StringComparer.Ordinal)
                     .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase))
        {
            var folder = new ImportFolderNodeViewModel(folderName, this);
            if (itemsByFolder.TryGetValue(folderName, out var nested))
            {
                foreach (var item in nested
                             .OrderBy(entry => entry.Title, StringComparer.CurrentCultureIgnoreCase)
                             .ThenBy(entry => entry.Index))
                {
                    folder.Items.Add(CreateItemNode(item, folder));
                }
            }

            folder.SyncFromChildren();
            Roots.Add(folder);
        }

        foreach (var item in rootItems
                     .OrderBy(entry => entry.Title, StringComparer.CurrentCultureIgnoreCase)
                     .ThenBy(entry => entry.Index))
        {
            Roots.Add(CreateItemNode(item, parent: null));
        }
    }

    private ImportItemNodeViewModel CreateItemNode(ImportPackageItem item, ImportFolderNodeViewModel? parent) =>
        new(item.Index, item.Title, item.ItemCount, this, parent);
}

public partial class ImportFolderNodeViewModel : ViewModelBase, IExpandableTreeNode
{
    private readonly ImportPackageViewModel _owner;
    private bool _suppress;

    public ImportFolderNodeViewModel(string name, ImportPackageViewModel owner)
    {
        Name = name;
        _owner = owner;
    }

    public string Name { get; }

    public ObservableCollection<ImportItemNodeViewModel> Items { get; } = [];

    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;

    [ObservableProperty]
    public partial bool IsChecked { get; set; } = true;

    partial void OnIsCheckedChanged(bool value)
    {
        if (_suppress)
        {
            return;
        }

        _suppress = true;
        try
        {
            foreach (var item in Items)
            {
                item.SetCheckedFromParent(value);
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
            return;
        }

        _suppress = true;
        try
        {
            IsChecked = Items.All(item => item.IsChecked);
        }
        finally
        {
            _suppress = false;
        }
    }
}

public partial class ImportItemNodeViewModel : ViewModelBase, IExpandableTreeNode
{
    private readonly ImportPackageViewModel _owner;
    private readonly ImportFolderNodeViewModel? _parent;
    private bool _suppress;

    public ImportItemNodeViewModel(
        int index,
        string title,
        int itemCount,
        ImportPackageViewModel owner,
        ImportFolderNodeViewModel? parent)
    {
        Index = index;
        Title = title;
        ItemCount = itemCount;
        _owner = owner;
        _parent = parent;
    }

    public int Index { get; }

    public string Title { get; }

    public int ItemCount { get; }

    public string DisplayLabel => $"{Title} ({ItemCount})";

    /// <summary>Unused for items; present so TreeViewItem IsExpanded binding is safe.</summary>
    public bool IsExpanded { get; set; }

    [ObservableProperty]
    public partial bool IsChecked { get; set; } = true;

    partial void OnIsCheckedChanged(bool value)
    {
        if (_suppress)
        {
            return;
        }

        _parent?.SyncFromChildren();
        _owner.NotifySelectionChanged();
    }

    public void SetCheckedFromParent(bool value)
    {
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
}
