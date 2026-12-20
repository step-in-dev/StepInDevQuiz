using System.Collections.ObjectModel;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class TypingWorkspaceLibrary
{
    public List<TypingFolderSummary> Folders { get; } = [];

    public List<TypingTextLibraryEntry> Custom { get; } = [];

    public IReadOnlyList<BuiltInTypingText> BuiltIn { get; set; } = [];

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

    public static void SyncEditorRow(
        ObservableCollection<TypingTreeNodeViewModel> customNodes,
        TypingTextEditorViewModel editor)
    {
        if (FindCustom(customNodes, editor.Id) is not { } node)
        {
            return;
        }

        node.Apply(new TypingTextLibraryEntry(
            editor.Id,
            editor.Title,
            editor.Language,
            editor.Code,
            node.FolderId,
            editor.Body?.Length ?? 0,
            editor.IsReady,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow));
    }

    public TypingTreeNodeViewModel? Rebuild(
        ObservableCollection<TypingTreeNodeViewModel> customNodes,
        ObservableCollection<TypingTreeNodeViewModel> builtInNodes,
        TypingLanguage? languageFilter,
        string searchText,
        TypingTreeNodeViewModel? selected)
    {
        TypingLibraryProjection.Rebuild(
            customNodes,
            builtInNodes,
            Folders,
            Custom,
            BuiltIn,
            languageFilter,
            searchText);
        return RestoreSelection(customNodes, builtInNodes, selected);
    }

    public static TypingCustomTextNodeViewModel? FindCustom(
        ObservableCollection<TypingTreeNodeViewModel> customNodes,
        Guid id) =>
        customNodes.OfType<TypingCustomTextNodeViewModel>().FirstOrDefault(node => node.Id == id);

    public static async Task<string> ReadImportTextAsync(string path)
    {
        var info = new FileInfo(path);
        if (info.Length > TypingLimits.MaxTextFileBytes)
        {
            throw new InvalidTypingTextException("Файл не должен превышать 256 КБ.");
        }

        return await File.ReadAllTextAsync(path);
    }

    private static TypingTreeNodeViewModel? RestoreSelection(
        ObservableCollection<TypingTreeNodeViewModel> customNodes,
        ObservableCollection<TypingTreeNodeViewModel> builtInNodes,
        TypingTreeNodeViewModel? previous) => previous switch
    {
        TypingCustomTextNodeViewModel custom => FindCustom(customNodes, custom.Id),
        TypingBuiltInTextNodeViewModel builtIn => builtInNodes
            .OfType<TypingBuiltInTextNodeViewModel>()
            .FirstOrDefault(node => node.Id == builtIn.Id),
        TypingFolderNodeViewModel folder => customNodes
            .OfType<TypingFolderNodeViewModel>()
            .FirstOrDefault(node => node.Id == folder.Id),
        _ => null
    };
}
