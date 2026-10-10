using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class QuizWorkspaceViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;
    private bool _suppressSelectionHandler;
    private QuizEditorViewModel? _selectedEditor;

    public QuizWorkspaceViewModel(MainViewModel shell)
    {
        _shell = shell;
    }

    public ObservableCollection<ViewModelBase> TreeRoots { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RenameFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveQuizCommand))]
    [NotifyCanExecuteChangedFor(nameof(TakeInBrowserCommand))]
    public partial ViewModelBase? SelectedNode { get; set; }

    public QuizEditorViewModel? SelectedEditor
    {
        get => _selectedEditor;
        private set
        {
            if (ReferenceEquals(_selectedEditor, value))
            {
                return;
            }

            if (_selectedEditor is not null)
            {
                _selectedEditor.TitleChanged -= OnEditorTitleChanged;
            }

            _selectedEditor = value;
            OnPropertyChanged();

            if (_selectedEditor is not null)
            {
                _selectedEditor.TitleChanged += OnEditorTitleChanged;
            }
        }
    }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public async Task LoadAsync()
    {
        try
        {
            await RebuildTreeAsync(selectQuizId: SelectedEditor?.Id);
            Status = string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    public async Task SelectQuizAsync(Guid quizId)
    {
        await EnsureCurrentSavedAsync();
        await RebuildTreeAsync(selectQuizId: quizId);
        await OpenQuizAsync(quizId);
    }

    public async Task EnsureCurrentSavedAsync()
    {
        if (SelectedEditor is null)
        {
            return;
        }

        try
        {
            await SelectedEditor.SaveQuietAsync();
            SyncSelectedNodeTitle();
        }
        catch (Exception ex)
        {
            Status = ex.Message;
            throw;
        }
    }

    partial void OnSelectedNodeChanged(ViewModelBase? value)
    {
        RenameFolderCommand.NotifyCanExecuteChanged();
        DeleteFolderCommand.NotifyCanExecuteChanged();
        MoveQuizCommand.NotifyCanExecuteChanged();
        TakeInBrowserCommand.NotifyCanExecuteChanged();

        if (_suppressSelectionHandler)
        {
            return;
        }

        _ = HandleSelectionChangedAsync(value);
    }

    private async Task HandleSelectionChangedAsync(ViewModelBase? value)
    {
        try
        {
            if (value is QuizNodeViewModel quizNode)
            {
                if (SelectedEditor?.Id == quizNode.Id)
                {
                    return;
                }

                await EnsureCurrentSavedAsync();
                await OpenQuizAsync(quizNode.Id);
                return;
            }

            if (SelectedEditor is not null)
            {
                await EnsureCurrentSavedAsync();
            }
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    private async Task OpenQuizAsync(Guid quizId)
    {
        var draft = await _shell.UseDraftServiceAsync(service => service.GetById(quizId));
        SelectedEditor = new QuizEditorViewModel(_shell, draft);
        Status = string.Empty;
    }

    private void OnEditorTitleChanged(object? sender, EventArgs e) => SyncSelectedNodeTitle();

    private void SyncSelectedNodeTitle()
    {
        if (SelectedEditor is null)
        {
            return;
        }

        var node = FindQuizNode(SelectedEditor.Id);
        node?.UpdateTitle(SelectedEditor.Title);
    }

    [RelayCommand]
    private async Task NewQuizAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var folderId = ResolveTargetFolderId();
            var id = await _shell.UseDraftServiceAsync(service => service.Create(folderId));
            await RebuildTreeAsync(selectQuizId: id);
            await OpenQuizAsync(id);
            Status = string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private async Task GenerateQuizAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            await _shell.ShowGenerateQuizAsync();
            Status = string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private async Task OpenSettingsAsync()
    {
        try
        {
            await _shell.ShowLlmSettingsAsync();
            Status = string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private async Task NewFolderAsync()
    {
        try
        {
            var name = await _shell.PromptTextAsync("Новая папка", "Название папки", string.Empty, "Название");
            if (name is null)
            {
                return;
            }

            var id = await _shell.UseFolderServiceAsync(service => service.Create(name));
            await RebuildTreeAsync(selectQuizId: SelectedEditor?.Id, selectFolderId: id);
            Status = string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRenameFolder))]
    private async Task RenameFolderAsync()
    {
        if (SelectedNode is not FolderNodeViewModel folder)
        {
            return;
        }

        try
        {
            var name = await _shell.PromptTextAsync("Переименовать папку", "Новое название", folder.Name, "Название");
            if (name is null)
            {
                return;
            }

            await _shell.UseFolderServiceAsync(service => service.Rename(folder.Id, name));
            await RebuildTreeAsync(selectQuizId: SelectedEditor?.Id, selectFolderId: folder.Id);
            Status = string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(CanDeleteFolder))]
    private async Task DeleteFolderAsync()
    {
        if (SelectedNode is not FolderNodeViewModel folder)
        {
            return;
        }

        try
        {
            var confirmed = await _shell.ConfirmAsync(
                "Удалить папку",
                $"Удалить папку «{folder.Name}»? Тесты останутся в корне.");
            if (!confirmed)
            {
                return;
            }

            await EnsureCurrentSavedAsync();
            await _shell.UseFolderServiceAsync(service => service.Delete(folder.Id));
            await RebuildTreeAsync(selectQuizId: SelectedEditor?.Id);
            Status = string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(CanMoveQuiz))]
    private async Task MoveQuizAsync()
    {
        var quizNode = SelectedNode as QuizNodeViewModel
            ?? (SelectedEditor is not null ? FindQuizNode(SelectedEditor.Id) : null);
        if (quizNode is null)
        {
            return;
        }

        try
        {
            var folders = await _shell.UseFolderServiceAsync(service => service.List());
            var destination = await _shell.PickFolderDestinationAsync(folders, quizNode.FolderId);
            if (destination is null)
            {
                return;
            }

            await EnsureCurrentSavedAsync();
            await _shell.UseDraftServiceAsync(service => service.MoveToFolder(quizNode.Id, destination.FolderId));
            await RebuildTreeAsync(selectQuizId: quizNode.Id);
            Status = string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(CanTakeInBrowser))]
    private void TakeInBrowser()
    {
        var quizId = SelectedNode is QuizNodeViewModel node
            ? node.Id
            : SelectedEditor?.Id;
        if (quizId is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_shell.ListenUrl))
        {
            Status = "Локальный сервер не запущен.";
            return;
        }

        var url = $"{_shell.ListenUrl.TrimEnd('/')}/take/{quizId}";
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            Status = string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    private bool CanRenameFolder() => SelectedNode is FolderNodeViewModel;

    private bool CanDeleteFolder() => SelectedNode is FolderNodeViewModel;

    private bool CanMoveQuiz() =>
        SelectedNode is QuizNodeViewModel || SelectedEditor is not null;

    private bool CanTakeInBrowser() =>
        (SelectedNode is QuizNodeViewModel || SelectedEditor is not null)
        && !string.IsNullOrWhiteSpace(_shell.ListenUrl);

    private Guid? ResolveTargetFolderId() =>
        SelectedNode switch
        {
            FolderNodeViewModel folder => folder.Id,
            QuizNodeViewModel quiz => quiz.FolderId,
            _ => null
        };

    private async Task RebuildTreeAsync(Guid? selectQuizId = null, Guid? selectFolderId = null)
    {
        var expanded = TreeRoots
            .OfType<FolderNodeViewModel>()
            .ToDictionary(folder => folder.Id, folder => folder.IsExpanded);

        var folders = await _shell.UseFolderServiceAsync(service => service.List());
        var quizzes = await _shell.UseDraftServiceAsync(service => service.ListLibrary());

        var folderNodes = folders
            .OrderBy(folder => folder.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(folder =>
            {
                var node = new FolderNodeViewModel(folder.Id, folder.Name)
                {
                    IsExpanded = expanded.GetValueOrDefault(folder.Id, true)
                };
                return node;
            })
            .ToDictionary(folder => folder.Id);

        foreach (var quiz in quizzes.OrderByDescending(item => item.UpdatedAt))
        {
            var quizNode = new QuizNodeViewModel(quiz);
            if (quiz.FolderId is Guid folderId && folderNodes.TryGetValue(folderId, out var folderNode))
            {
                folderNode.Quizzes.Add(quizNode);
            }
        }

        var roots = new List<ViewModelBase>();
        roots.AddRange(folderNodes.Values);
        roots.AddRange(
            quizzes
                .Where(quiz => quiz.FolderId is null)
                .OrderByDescending(quiz => quiz.UpdatedAt)
                .Select(quiz => new QuizNodeViewModel(quiz)));

        _suppressSelectionHandler = true;
        try
        {
            TreeRoots.Clear();
            foreach (var root in roots)
            {
                TreeRoots.Add(root);
            }

            if (selectQuizId is Guid quizId)
            {
                SelectNodeForQuiz(quizId);
            }
            else if (selectFolderId is Guid folderId && folderNodes.TryGetValue(folderId, out var folderNode))
            {
                SelectedNode = folderNode;
            }
        }
        finally
        {
            _suppressSelectionHandler = false;
        }
    }

    private void SelectNodeForQuiz(Guid quizId)
    {
        var node = FindQuizNode(quizId);
        if (node is null)
        {
            return;
        }

        if (node.FolderId is Guid folderId)
        {
            var folder = TreeRoots.OfType<FolderNodeViewModel>().FirstOrDefault(item => item.Id == folderId);
            if (folder is not null)
            {
                folder.IsExpanded = true;
            }
        }

        _suppressSelectionHandler = true;
        try
        {
            SelectedNode = node;
        }
        finally
        {
            _suppressSelectionHandler = false;
        }
    }

    private QuizNodeViewModel? FindQuizNode(Guid quizId)
    {
        foreach (var root in TreeRoots)
        {
            if (root is QuizNodeViewModel quiz && quiz.Id == quizId)
            {
                return quiz;
            }

            if (root is FolderNodeViewModel folder)
            {
                var nested = folder.Quizzes.FirstOrDefault(item => item.Id == quizId);
                if (nested is not null)
                {
                    return nested;
                }
            }
        }

        return null;
    }
}
