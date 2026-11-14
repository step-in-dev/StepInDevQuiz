using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class ImportPackageViewModel : ViewModelBase
{
    public ImportPackageViewModel(QuizPackageDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        BuildTree(document);
    }

    public ObservableCollection<ViewModelBase> Roots { get; } = [];

    public Action<QuizPackageImportSelection?>? CloseRequested { get; set; }

    public QuizPackageImportSelection BuildSelection()
    {
        var quizIndexes = new List<int>();
        var emptyFolderNames = new List<string>();

        foreach (var root in Roots)
        {
            switch (root)
            {
                case ImportQuizNodeViewModel quiz when quiz.IsChecked:
                    quizIndexes.Add(quiz.Index);
                    break;
                case ImportFolderNodeViewModel folder:
                    if (folder.Quizzes.Count == 0)
                    {
                        if (folder.IsChecked)
                        {
                            emptyFolderNames.Add(folder.Name);
                        }

                        break;
                    }

                    foreach (var quiz in folder.Quizzes.Where(item => item.IsChecked))
                    {
                        quizIndexes.Add(quiz.Index);
                    }

                    break;
            }
        }

        return new QuizPackageImportSelection(quizIndexes, emptyFolderNames);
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
        return selection.QuizIndexes.Count > 0 || selection.FolderNames.Count > 0;
    }

    internal void NotifySelectionChanged() => ImportCommand.NotifyCanExecuteChanged();

    private void BuildTree(QuizPackageDocument document)
    {
        var quizzes = document.Quizzes ?? [];
        var folderNames = (document.Folders ?? [])
            .Select(name => name?.Trim() ?? string.Empty)
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var quizzesByFolder = new Dictionary<string, List<(int Index, QuizPackageEntry Entry)>>(StringComparer.Ordinal);
        var rootQuizzes = new List<(int Index, QuizPackageEntry Entry)>();

        for (var index = 0; index < quizzes.Count; index++)
        {
            var entry = quizzes[index];
            var folderName = entry.FolderName?.Trim() ?? string.Empty;
            if (folderName.Length == 0)
            {
                rootQuizzes.Add((index, entry));
                continue;
            }

            if (!quizzesByFolder.TryGetValue(folderName, out var list))
            {
                list = [];
                quizzesByFolder[folderName] = list;
            }

            list.Add((index, entry));
        }

        foreach (var folderName in folderNames.Union(quizzesByFolder.Keys, StringComparer.Ordinal)
                     .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase))
        {
            var folder = new ImportFolderNodeViewModel(folderName, this);
            if (quizzesByFolder.TryGetValue(folderName, out var nested))
            {
                foreach (var (index, entry) in nested
                             .OrderBy(item => FormatTitle(item.Entry.Title), StringComparer.CurrentCultureIgnoreCase)
                             .ThenBy(item => item.Index))
                {
                    folder.Quizzes.Add(CreateQuizNode(index, entry, folder));
                }
            }

            folder.SyncFromChildren();
            Roots.Add(folder);
        }

        foreach (var (index, entry) in rootQuizzes
                     .OrderBy(item => FormatTitle(item.Entry.Title), StringComparer.CurrentCultureIgnoreCase)
                     .ThenBy(item => item.Index))
        {
            Roots.Add(CreateQuizNode(index, entry, parent: null));
        }
    }

    private ImportQuizNodeViewModel CreateQuizNode(int index, QuizPackageEntry entry, ImportFolderNodeViewModel? parent)
    {
        var questionCount = entry.Questions?.Count ?? 0;
        return new ImportQuizNodeViewModel(index, FormatTitle(entry.Title), questionCount, this, parent);
    }

    private static string FormatTitle(string? title) =>
        string.IsNullOrWhiteSpace(title) ? "Без названия" : title;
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

    public ObservableCollection<ImportQuizNodeViewModel> Quizzes { get; } = [];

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
            foreach (var quiz in Quizzes)
            {
                quiz.SetCheckedFromParent(value);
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
        if (Quizzes.Count == 0)
        {
            return;
        }

        _suppress = true;
        try
        {
            IsChecked = Quizzes.All(quiz => quiz.IsChecked);
        }
        finally
        {
            _suppress = false;
        }
    }
}

public partial class ImportQuizNodeViewModel : ViewModelBase, IExpandableTreeNode
{
    private readonly ImportPackageViewModel _owner;
    private readonly ImportFolderNodeViewModel? _parent;
    private bool _suppress;

    public ImportQuizNodeViewModel(
        int index,
        string title,
        int questionCount,
        ImportPackageViewModel owner,
        ImportFolderNodeViewModel? parent)
    {
        Index = index;
        Title = title;
        QuestionCount = questionCount;
        _owner = owner;
        _parent = parent;
    }

    public int Index { get; }

    public string Title { get; }

    public int QuestionCount { get; }

    public string DisplayLabel => $"{Title} ({QuestionCount})";

    /// <summary>Unused for quizzes; present so TreeViewItem IsExpanded binding is safe.</summary>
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
