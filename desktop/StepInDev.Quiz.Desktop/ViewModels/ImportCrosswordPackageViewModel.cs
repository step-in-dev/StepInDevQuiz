using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class ImportCrosswordPackageViewModel : ViewModelBase
{
    public ImportCrosswordPackageViewModel(CrosswordPackageDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        BuildTree(document);
    }

    public ObservableCollection<ViewModelBase> Roots { get; } = [];

    public Action<CrosswordPackageImportSelection?>? CloseRequested { get; set; }

    public CrosswordPackageImportSelection BuildSelection()
    {
        var crosswordIndexes = new List<int>();
        var emptyFolderNames = new List<string>();

        foreach (var root in Roots)
        {
            switch (root)
            {
                case ImportCrosswordItemNodeViewModel crossword when crossword.IsChecked:
                    crosswordIndexes.Add(crossword.Index);
                    break;
                case ImportCrosswordFolderNodeViewModel folder:
                    if (folder.Items.Count == 0)
                    {
                        if (folder.IsChecked)
                        {
                            emptyFolderNames.Add(folder.Name);
                        }

                        break;
                    }

                    foreach (var item in folder.Items.Where(node => node.IsChecked))
                    {
                        crosswordIndexes.Add(item.Index);
                    }

                    break;
            }
        }

        return new CrosswordPackageImportSelection(crosswordIndexes, emptyFolderNames);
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
        return selection.CrosswordIndexes.Count > 0 || selection.FolderNames.Count > 0;
    }

    internal void NotifySelectionChanged() => ImportCommand.NotifyCanExecuteChanged();

    private void BuildTree(CrosswordPackageDocument document)
    {
        var crosswords = document.Crosswords ?? [];
        var folderNames = (document.Folders ?? [])
            .Select(name => name?.Trim() ?? string.Empty)
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var byFolder = new Dictionary<string, List<(int Index, CrosswordPackageEntry Entry)>>(StringComparer.Ordinal);
        var rootItems = new List<(int Index, CrosswordPackageEntry Entry)>();

        for (var index = 0; index < crosswords.Count; index++)
        {
            var entry = crosswords[index];
            var folderName = entry.FolderName?.Trim() ?? string.Empty;
            if (folderName.Length == 0)
            {
                rootItems.Add((index, entry));
                continue;
            }

            if (!byFolder.TryGetValue(folderName, out var list))
            {
                list = [];
                byFolder[folderName] = list;
            }

            list.Add((index, entry));
        }

        foreach (var folderName in folderNames.Union(byFolder.Keys, StringComparer.Ordinal)
                     .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase))
        {
            var folder = new ImportCrosswordFolderNodeViewModel(folderName, this);
            if (byFolder.TryGetValue(folderName, out var nested))
            {
                foreach (var (index, entry) in nested
                             .OrderBy(item => CrosswordText.DisplayTitle(item.Entry.Title), StringComparer.CurrentCultureIgnoreCase)
                             .ThenBy(item => item.Index))
                {
                    folder.Items.Add(CreateItemNode(index, entry, folder));
                }
            }

            folder.SyncFromChildren();
            Roots.Add(folder);
        }

        foreach (var (index, entry) in rootItems
                     .OrderBy(item => CrosswordText.DisplayTitle(item.Entry.Title), StringComparer.CurrentCultureIgnoreCase)
                     .ThenBy(item => item.Index))
        {
            Roots.Add(CreateItemNode(index, entry, parent: null));
        }
    }

    private ImportCrosswordItemNodeViewModel CreateItemNode(
        int index,
        CrosswordPackageEntry entry,
        ImportCrosswordFolderNodeViewModel? parent)
    {
        var wordCount = entry.Placements?.Count ?? 0;
        return new ImportCrosswordItemNodeViewModel(
            index,
            CrosswordText.DisplayTitle(entry.Title),
            wordCount,
            this,
            parent);
    }
}

public partial class ImportCrosswordFolderNodeViewModel : ViewModelBase, IExpandableTreeNode
{
    private readonly ImportCrosswordPackageViewModel _owner;
    private bool _suppress;

    public ImportCrosswordFolderNodeViewModel(string name, ImportCrosswordPackageViewModel owner)
    {
        Name = name;
        _owner = owner;
    }

    public string Name { get; }

    public ObservableCollection<ImportCrosswordItemNodeViewModel> Items { get; } = [];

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

public partial class ImportCrosswordItemNodeViewModel : ViewModelBase, IExpandableTreeNode
{
    private readonly ImportCrosswordPackageViewModel _owner;
    private readonly ImportCrosswordFolderNodeViewModel? _parent;
    private bool _suppress;

    public ImportCrosswordItemNodeViewModel(
        int index,
        string title,
        int wordCount,
        ImportCrosswordPackageViewModel owner,
        ImportCrosswordFolderNodeViewModel? parent)
    {
        Index = index;
        Title = title;
        WordCount = wordCount;
        _owner = owner;
        _parent = parent;
    }

    public int Index { get; }

    public string Title { get; }

    public int WordCount { get; }

    public string DisplayLabel => $"{Title} ({WordCount})";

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
