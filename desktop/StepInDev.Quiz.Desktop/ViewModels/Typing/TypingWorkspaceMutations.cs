using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class TypingWorkspaceMutations
{
    private readonly TypingWorkspaceViewModel _workspace;

    public TypingWorkspaceMutations(TypingWorkspaceViewModel workspace) => _workspace = workspace;

    public async Task NewTextAsync()
    {
        await _workspace.EnsureCurrentSavedAsync();
        var language = _workspace.SelectedLanguageFilter ?? TypingLanguage.Ru;
        var folderId = _workspace.SelectedNode is TypingFolderNodeViewModel folder ? folder.Id : (Guid?)null;
        var id = await _workspace.Shell.Services.For<ITypingTextService>().UseAsync(service =>
            service.Create(string.Empty, language, string.Empty, folderId));
        await _workspace.LoadAsync();
        _workspace.IsCustomSectionExpanded = true;
        await _workspace.OpenCustomAsync(id);
    }

    public async Task NewFolderAsync()
    {
        var name = await _workspace.PromptTextAsync("Новая папка", "Название папки", string.Empty, "Название");
        if (name is null)
        {
            return;
        }

        var id = await _workspace.Shell.Services.For<ITypingFolderService>().UseAsync(service => service.Create(name));
        _workspace.IsCustomSectionExpanded = true;
        await _workspace.LoadAsync();
        _workspace.SelectFolder(id);
    }

    public async Task ImportTxtAsync()
    {
        await _workspace.EnsureCurrentSavedAsync();
        var path = _workspace.PickOpenTxtPathAsync is not null
            ? await _workspace.PickOpenTxtPathAsync()
            : await ShellDialogs.PickOpenTxtPathAsync();
        if (path is null)
        {
            return;
        }

        var body = await TypingWorkspaceLibrary.ReadImportTextAsync(path);
        var title = Path.GetFileNameWithoutExtension(path).Trim();
        if (title.Length > TypingLimits.MaxTitleLength)
        {
            title = title[..TypingLimits.MaxTitleLength].TrimEnd();
        }
        var language = _workspace.SelectedLanguageFilter ?? TypingLanguage.Ru;
        var folderId = _workspace.SelectedNode is TypingFolderNodeViewModel folder ? folder.Id : (Guid?)null;
        var id = await _workspace.Shell.Services.For<ITypingTextService>().UseAsync(service =>
            service.Create(title, language, body, folderId));
        await _workspace.LoadAsync();
        _workspace.IsCustomSectionExpanded = true;
        await _workspace.OpenCustomAsync(id);
    }

    public async Task RenameFolderAsync()
    {
        if (_workspace.SelectedNode is not TypingFolderNodeViewModel folder)
        {
            return;
        }

        var name = await _workspace.PromptTextAsync(
            "Переименовать папку", "Новое название", folder.Name, "Название");
        if (name is null)
        {
            return;
        }

        await _workspace.Shell.Services.For<ITypingFolderService>().UseAsync(service =>
            service.Rename(folder.Id, name));
        await _workspace.LoadAsync();
        _workspace.SelectFolder(folder.Id);
    }

    public async Task DeleteSelectedAsync()
    {
        if (_workspace.SelectedNode is TypingFolderNodeViewModel folder)
        {
            await DeleteFolderAsync(folder);
            return;
        }

        if (_workspace.SelectedNode is TypingCustomTextNodeViewModel text)
        {
            await DeleteTextAsync(text);
        }
    }

    public async Task DuplicateSelectedAsync()
    {
        await _workspace.EnsureCurrentSavedAsync();
        Guid id;
        if (_workspace.SelectedNode is TypingBuiltInTextNodeViewModel builtIn)
        {
            id = await DuplicateBuiltInAsync(builtIn.Id);
        }
        else if (_workspace.Editor is { IsBuiltIn: false } editor)
        {
            id = await _workspace.Shell.Services.For<ITypingTextService>().UseAsync(service =>
                service.Create(editor.Title, editor.Language, editor.Body, folderId: null));
        }
        else if (_workspace.Editor is { IsBuiltIn: true, BuiltInId: { } builtInId })
        {
            id = await DuplicateBuiltInAsync(builtInId);
        }
        else
        {
            return;
        }

        await _workspace.LoadAsync();
        _workspace.IsCustomSectionExpanded = true;
        await _workspace.OpenCustomAsync(id);
    }

    public Task MoveSelectedAsync(Guid? folderId) =>
        _workspace.SelectedNode is TypingCustomTextNodeViewModel text
            ? MoveTextAsync(text, folderId)
            : Task.CompletedTask;

    private async Task DeleteFolderAsync(TypingFolderNodeViewModel folder)
    {
        var confirmed = await _workspace.ConfirmAsync(
            "Удалить папку",
            DeleteFolderConfirmMessage(folder));
        if (!confirmed)
        {
            return;
        }

        var detachedEditor = await OpenEditorIsInFolderAsync(folder.Id) ? _workspace.Editor : null;
        if (detachedEditor is not null)
        {
            detachedEditor.Detach();
        }
        else
        {
            await _workspace.EnsureCurrentSavedAsync();
        }

        try
        {
            await _workspace.Shell.Services.For<ITypingFolderService>().UseAsync(service =>
                service.Delete(folder.Id));
        }
        catch
        {
            detachedEditor?.ResumeAutosave();
            throw;
        }

        _workspace.ClearEditorPane();
        await _workspace.LoadAsync();
    }

    private string DeleteFolderConfirmMessage(TypingFolderNodeViewModel folder)
    {
        if (_workspace.CountTextsInFolder(folder.Id) > folder.ItemCount)
        {
            return $"В папке «{folder.Name}» есть тексты, которые сейчас скрыты. Папка и все тексты в ней будут удалены. Продолжить?";
        }

        return $"Папка «{folder.Name}» и тексты в ней будут удалены. Продолжить?";
    }

    private async Task DeleteTextAsync(TypingCustomTextNodeViewModel text)
    {
        var confirmed = await _workspace.ConfirmAsync(
            "Удалить текст",
            $"Текст «{text.DisplayTitle}» будет удалён. Продолжить?");
        if (!confirmed)
        {
            return;
        }

        TypingTextEditorViewModel? detachedEditor = null;
        if (_workspace.Editor is { IsCustom: true } editor && editor.Id == text.Id)
        {
            editor.Detach();
            detachedEditor = editor;
        }
        else
        {
            await _workspace.EnsureCurrentSavedAsync();
        }

        try
        {
            await _workspace.Shell.Services.For<ITypingTextService>().UseAsync(service =>
                service.Delete(text.Id));
        }
        catch
        {
            detachedEditor?.ResumeAutosave();
            throw;
        }

        _workspace.ClearEditorPane();
        await _workspace.LoadAsync();
    }

    private async Task<bool> OpenEditorIsInFolderAsync(Guid folderId)
    {
        if (_workspace.Editor is not { IsCustom: true } editor)
        {
            return false;
        }

        if (_workspace.FindCustomNode(editor.Id) is { } node)
        {
            return node.FolderId == folderId;
        }

        var details = await _workspace.Shell.Services.For<ITypingTextService>().UseAsync(service =>
            service.GetById(editor.Id));
        return details.FolderId == folderId;
    }

    private async Task MoveTextAsync(TypingCustomTextNodeViewModel text, Guid? folderId)
    {
        await _workspace.EnsureCurrentSavedAsync();
        await _workspace.Shell.Services.For<ITypingTextService>().UseAsync(service =>
            service.MoveToFolder(text.Id, folderId));
        await _workspace.LoadAsync();
        await _workspace.OpenCustomAsync(text.Id);
    }

    private Task<Guid> DuplicateBuiltInAsync(string builtInId) =>
        _workspace.Shell.Services.For<ITypingTextService>().UseAsync(service =>
            service.DuplicateBuiltIn(builtInId, folderId: null));
}
