using System.Collections.ObjectModel;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class TypingWorkspaceLibrary
{
    private readonly Dictionary<Guid, bool> _customFolderExpanded = [];
    private readonly Dictionary<string, bool> _builtInGroupExpanded = [];
    private bool _wasSearching;

    public List<TypingFolderSummary> Folders { get; } = [];

    public List<TypingTextLibraryEntry> Custom { get; } = [];

    public IReadOnlyList<BuiltInTypingText> BuiltIn { get; set; } = [];

    public TypingLibraryProjectionCounts LastCounts { get; private set; }

    public void Replace(
        IReadOnlyList<TypingFolderSummary> folders,
        IReadOnlyList<TypingTextLibraryEntry> custom,
        IReadOnlyList<BuiltInTypingText> builtIn)
    {
        Folders.Clear();
        Folders.AddRange(folders);
        Custom.Clear();
        Custom.AddRange(custom);
        BuiltIn = builtIn;
    }

    public void RefreshMoveTargets(ObservableCollection<TypingFolderSummary> targets)
    {
        targets.Clear();
        foreach (var folder in Folders.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            targets.Add(folder);
        }
    }

    public void MarkSaved(Guid textId, TypingTextEditorViewModel editor)
    {
        var index = Custom.FindIndex(item => item.Id == textId);
        if (index < 0 || editor.Id != textId)
        {
            return;
        }

        var current = Custom[index];
        Custom[index] = current with
        {
            Title = editor.Title,
            Language = editor.Language,
            CharCount = editor.Body?.Length ?? 0,
            IsReady = editor.IsReady,
            UpdatedAt = DateTimeOffset.UtcNow
        };
    }

    public void SyncEditorRow(
        ObservableCollection<TypingTreeNodeViewModel> customNodes,
        TypingTextEditorViewModel editor)
    {
        if (FindCustom(customNodes, editor.Id) is not { } node)
        {
            return;
        }

        var cached = Custom.Find(item => item.Id == editor.Id);
        node.Apply(new TypingTextLibraryEntry(
            editor.Id,
            editor.Title,
            editor.Language,
            editor.Code,
            node.FolderId,
            editor.Body?.Length ?? 0,
            editor.IsReady,
            cached?.CreatedAt ?? DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow));
    }

    public TypingTreeNodeViewModel? Rebuild(
        ObservableCollection<TypingTreeNodeViewModel> customNodes,
        ObservableCollection<TypingTreeNodeViewModel> builtInNodes,
        TypingLanguage? languageFilter,
        string searchText,
        TypingTreeNodeViewModel? selected)
    {
        var isSearching = !string.IsNullOrWhiteSpace(searchText);
        if (!_wasSearching)
        {
            SnapshotExpansion(customNodes, builtInNodes);
        }

        LastCounts = TypingLibraryProjection.Rebuild(
            customNodes,
            builtInNodes,
            new TypingLibraryProjectionRequest(
                Folders,
                Custom,
                BuiltIn,
                languageFilter,
                searchText,
                _customFolderExpanded,
                _builtInGroupExpanded));
        _wasSearching = isSearching;
        var restored = RestoreSelection(customNodes, builtInNodes, selected);
        Reveal(customNodes, builtInNodes, restored);
        return restored;
    }

    public static IEnumerable<TypingTreeNodeViewModel> EnumerateAll(
        IEnumerable<TypingTreeNodeViewModel> roots)
    {
        foreach (var node in roots)
        {
            yield return node;
            if (ChildCollection(node) is not { } children)
            {
                continue;
            }

            foreach (var child in EnumerateAll(children))
            {
                yield return child;
            }
        }
    }

    public static TypingCustomTextNodeViewModel? FindCustom(
        IEnumerable<TypingTreeNodeViewModel> customNodes,
        Guid id) =>
        EnumerateAll(customNodes).OfType<TypingCustomTextNodeViewModel>()
            .FirstOrDefault(node => node.Id == id);

    public static TypingBuiltInTextNodeViewModel? FindBuiltIn(
        IEnumerable<TypingTreeNodeViewModel> builtInNodes,
        string id) =>
        EnumerateAll(builtInNodes).OfType<TypingBuiltInTextNodeViewModel>()
            .FirstOrDefault(node => node.Id == id);

    public static TypingFolderNodeViewModel? FindFolder(
        IEnumerable<TypingTreeNodeViewModel> customNodes,
        Guid id) =>
        EnumerateAll(customNodes).OfType<TypingFolderNodeViewModel>()
            .FirstOrDefault(node => node.Id == id);

    public static void Reveal(
        IEnumerable<TypingTreeNodeViewModel> customNodes,
        IEnumerable<TypingTreeNodeViewModel> builtInNodes,
        TypingTreeNodeViewModel? target)
    {
        if (target is null)
        {
            return;
        }

        ExpandAncestorsOf(customNodes, target);
        ExpandAncestorsOf(builtInNodes, target);
    }

    public static bool ExpandAncestorsOf(
        IEnumerable<TypingTreeNodeViewModel> roots,
        TypingTreeNodeViewModel target)
    {
        foreach (var node in roots)
        {
            if (ReferenceEquals(node, target))
            {
                return true;
            }

            if (ChildCollection(node) is { } children && ExpandAncestorsOf(children, target))
            {
                node.IsExpanded = true;
                return true;
            }
        }

        return false;
    }

    public static async Task<string> ReadImportTextAsync(string path)
    {
        var info = new FileInfo(path);
        if (info.Length > TypingLimits.MaxTextFileBytes)
        {
            throw new InvalidTypingTextException("Файл не должен превышать 256 КБ.");
        }

        return await File.ReadAllTextAsync(path);
    }

    private void SnapshotExpansion(
        IEnumerable<TypingTreeNodeViewModel> customNodes,
        IEnumerable<TypingTreeNodeViewModel> builtInNodes)
    {
        SnapshotVisible(customNodes, parentExpanded: true);
        SnapshotVisible(builtInNodes, parentExpanded: true);
    }

    private void SnapshotVisible(IEnumerable<TypingTreeNodeViewModel> nodes, bool parentExpanded)
    {
        if (!parentExpanded)
        {
            return;
        }

        foreach (var node in nodes)
        {
            if (node is TypingFolderNodeViewModel folder)
            {
                _customFolderExpanded[folder.Id] = folder.IsExpanded;
                SnapshotVisible(folder.Items, folder.IsExpanded);
            }
            else if (node is TypingBuiltInGroupNodeViewModel group)
            {
                _builtInGroupExpanded[group.Key] = group.IsExpanded;
                SnapshotVisible(group.Items, group.IsExpanded);
            }
        }
    }

    private static TypingTreeNodeViewModel? RestoreSelection(
        ObservableCollection<TypingTreeNodeViewModel> customNodes,
        ObservableCollection<TypingTreeNodeViewModel> builtInNodes,
        TypingTreeNodeViewModel? previous) => previous switch
    {
        TypingCustomTextNodeViewModel custom => FindCustom(customNodes, custom.Id),
        TypingBuiltInTextNodeViewModel builtIn => FindBuiltIn(builtInNodes, builtIn.Id),
        TypingFolderNodeViewModel folder => FindFolder(customNodes, folder.Id),
        _ => null
    };

    private static ObservableCollection<TypingTreeNodeViewModel>? ChildCollection(
        TypingTreeNodeViewModel node) =>
        node switch
        {
            TypingFolderNodeViewModel folder => folder.Items,
            TypingBuiltInGroupNodeViewModel group => group.Items,
            _ => null
        };
}
