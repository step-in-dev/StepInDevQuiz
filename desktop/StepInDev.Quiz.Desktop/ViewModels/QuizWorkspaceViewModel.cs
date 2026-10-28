using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class QuizWorkspaceViewModel : ViewModelBase
{
    private static readonly StringComparer QuizTitleComparer = StringComparer.CurrentCultureIgnoreCase;

    private static readonly Comparer<QuizLibraryEntry> QuizLibraryEntryTitleComparer =
        Comparer<QuizLibraryEntry>.Create((left, right) =>
            CompareQuizTitles(left.Title, left.Id, right.Title, right.Id));

    private readonly MainViewModel _shell;
    private readonly Dictionary<Guid, QuizEditHistory> _editHistories = [];
    private bool _suppressSelectionHandler;
    private bool _suppressTreePaneWidthSave;
    private readonly DebounceGate _treePaneWidthSave = new();
    private QuizEditorViewModel? _selectedEditor;
    private QuestionContent? _copiedQuestion;

    public QuizWorkspaceViewModel(MainViewModel shell)
    {
        _shell = shell;
        AttemptsPanel = new QuizAttemptsPanelViewModel(shell, () => SelectedEditor);
    }

    public QuizAttemptsPanelViewModel AttemptsPanel { get; }

    public QuizEditHistory GetOrCreateEditHistory(QuizContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (_editHistories.TryGetValue(content.Id, out var existing))
        {
            if (!QuizEditHistory.SameEditableContent(existing.Tip, content))
            {
                existing.ResetTo(content);
            }

            return existing;
        }

        var history = new QuizEditHistory(content);
        _editHistories[content.Id] = history;
        return history;
    }

    public void DiscardEditHistory(Guid quizId) => _editHistories.Remove(quizId);

    public void DiscardEditHistories(IEnumerable<Guid> quizIds)
    {
        foreach (var quizId in quizIds)
        {
            _editHistories.Remove(quizId);
        }
    }

    public bool HasCopiedQuestion => _copiedQuestion is not null;

    public string CopiedQuestionPreview { get; private set; } = string.Empty;

    public QuestionContent? CopiedQuestion => _copiedQuestion;

    public void SetCopiedQuestion(QuestionContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        _copiedQuestion = content;
        CopiedQuestionPreview = QuestionClipboard.FormatPreview(content);
        OnPropertyChanged(nameof(HasCopiedQuestion));
        OnPropertyChanged(nameof(CopiedQuestionPreview));
        SelectedEditor?.NotifyPasteAvailabilityChanged();
    }

    public ObservableCollection<ViewModelBase> TreeRoots { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RenameFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteSelectedCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportPackageCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportDocxCommand))]
    [NotifyCanExecuteChangedFor(nameof(CreateVariantCommand))]
    public partial ViewModelBase? SelectedNode { get; set; }

    public IReadOnlyList<ViewModelBase> SelectedNodes { get; private set; } = [];

    public bool IsSingleFolderSelected => GetSingleSelectedFolder() is not null;

    public bool IsSingleQuizSelected => GetSingleSelectedQuiz() is not null;

    public void SetSelectedNodes(IReadOnlyList<ViewModelBase> nodes)
    {
        SelectedNodes = nodes ?? [];
        NotifySelectionDependentCommandsChanged();
        DeleteSelectedCommand.NotifyCanExecuteChanged();
        ExportPackageCommand.NotifyCanExecuteChanged();
        ExportDocxCommand.NotifyCanExecuteChanged();
        CreateVariantCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Test seam (pair with <see cref="MainViewModel.AttachServicesForTests"/>):
    /// attach an editor as <see cref="SelectedEditor"/> so clipboard paste CanExecute updates
    /// without opening a quiz via the workspace tree.
    /// </summary>
    internal void AttachEditorForTests(QuizEditorViewModel editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        SelectedEditor = editor;
    }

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
                _selectedEditor.Detach();
            }

            _selectedEditor = value;
            OnPropertyChanged();

            if (_selectedEditor is not null)
            {
                _selectedEditor.TitleChanged += OnEditorTitleChanged;
                _selectedEditor.NotifyPasteAvailabilityChanged();
            }

            AttemptsPanel.NotifySelectedEditorChanged();
        }
    }

    [ObservableProperty]
    public partial bool IsResultsTabSelected { get; set; }

    [ObservableProperty]
    public partial double TreePaneWidth { get; set; } = UiPreferences.DefaultTreePaneWidth;

    public async Task LoadAsync()
    {
        try
        {
            await LoadTreePaneWidthAsync();
            await RebuildTreeAsync(selectQuizId: SelectedEditor?.Id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    public void NotifySuccess(string message) =>
        _shell.Notifier.Show(message, NotificationType.Success);

    public void NotifyWarning(string message) =>
        _shell.Notifier.Show(message, NotificationType.Warning);

    public void NotifyError(string message) =>
        _shell.Notifier.Show(message, NotificationType.Error);

    public void NotifyCaughtError(Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);
        if (ex is QuizSaveException)
        {
            return;
        }

        NotifyError(ExceptionText.Format(ex));
    }

    private async Task LoadTreePaneWidthAsync()
    {
        var preferences = await _shell.UseUiPreferencesStoreAsync(store => store.Load());
        _suppressTreePaneWidthSave = true;
        try
        {
            TreePaneWidth = preferences.Normalized().TreePaneWidth;
        }
        finally
        {
            _suppressTreePaneWidthSave = false;
        }
    }

    partial void OnTreePaneWidthChanged(double value)
    {
        if (_suppressTreePaneWidthSave)
        {
            return;
        }

        var normalized = new UiPreferences(value).Normalized().TreePaneWidth;
        if (Math.Abs(normalized - value) > 0.01)
        {
            TreePaneWidth = normalized;
            return;
        }

        _ = PersistTreePaneWidthAsync(normalized);
    }

    private async Task PersistTreePaneWidthAsync(double width)
    {
        try
        {
            await _treePaneWidthSave.RunAsync(async cancellationToken =>
            {
                await Task.Delay(300, cancellationToken);
                await _shell.UseUiPreferencesStoreAsync(store =>
                    store.Update(current => current with { TreePaneWidth = width }, cancellationToken));
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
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

        await SelectedEditor.SaveQuietAsync();
        SyncSelectedNodeTitle();
    }

    partial void OnSelectedNodeChanged(ViewModelBase? value)
    {
        NotifySelectionDependentCommandsChanged();
        DeleteSelectedCommand.NotifyCanExecuteChanged();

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
            NotifyCaughtError(ex);
        }
    }

    private async Task OpenQuizAsync(Guid quizId)
    {
        var content = await _shell.UseQuizServiceAsync(service => service.GetById(quizId));
        SelectedEditor = new QuizEditorViewModel(_shell, this, content);
    }

    private void OnEditorTitleChanged(object? sender, EventArgs e) => SyncSelectedNodeTitle();

    private void SyncSelectedNodeTitle()
    {
        if (SelectedEditor is null)
        {
            return;
        }

        var node = FindQuizNode(SelectedEditor.Id);
        if (node is null)
        {
            return;
        }

        node.UpdateTitle(SelectedEditor.Title);
        ReorderQuizNode(node);
    }

    private void ReorderQuizNode(QuizNodeViewModel node)
    {
        if (node.FolderId is Guid folderId)
        {
            var folder = FindFolderNode(folderId);
            if (folder is null)
            {
                return;
            }

            ReorderInQuizList(folder.Quizzes, node);
            return;
        }

        var oldIndex = TreeRoots.IndexOf(node);
        if (oldIndex < 0)
        {
            return;
        }

        var folderCount = TreeRoots.OfType<FolderNodeViewModel>().Count();
        var before = TreeRoots
            .OfType<QuizNodeViewModel>()
            .Count(other => !ReferenceEquals(other, node) && CompareQuizNodes(other, node) < 0);
        var newIndex = folderCount + before;
        if (newIndex == oldIndex)
        {
            return;
        }

        // Avalonia TreeView can clear SelectedItem when the selected node is moved
        // (avaloniaui/avalonia#16279); suppress save-on-deselect and reselect the same instance.
        MoveKeepingQuizSelection(() => TreeRoots.Move(oldIndex, newIndex), node);
    }

    private void ReorderInQuizList(
        ObservableCollection<QuizNodeViewModel> quizzes,
        QuizNodeViewModel node)
    {
        var oldIndex = quizzes.IndexOf(node);
        if (oldIndex < 0)
        {
            return;
        }

        var before = quizzes.Count(
            other => !ReferenceEquals(other, node) && CompareQuizNodes(other, node) < 0);
        if (before == oldIndex)
        {
            return;
        }

        MoveKeepingQuizSelection(() => quizzes.Move(oldIndex, before), node);
    }

    private void MoveKeepingQuizSelection(Action move, QuizNodeViewModel node)
    {
        _suppressSelectionHandler = true;
        try
        {
            move();
            SelectedNode = node;
            SetSelectedNodes([node]);
        }
        finally
        {
            _suppressSelectionHandler = false;
        }
    }

    private static int CompareQuizNodes(QuizNodeViewModel left, QuizNodeViewModel right) =>
        CompareQuizTitles(left.DisplayTitle, left.Id, right.DisplayTitle, right.Id);

    private static int CompareQuizTitles(string leftTitle, Guid leftId, string rightTitle, Guid rightId)
    {
        var titleCmp = QuizTitleComparer.Compare(
            QuizNodeViewModel.FormatTitle(leftTitle),
            QuizNodeViewModel.FormatTitle(rightTitle));
        return titleCmp != 0 ? titleCmp : leftId.CompareTo(rightId);
    }

    /// <summary>
    /// Prefer the questions editor after create/generate; tree switches keep the current tab.
    /// </summary>
    public void ShowQuestionsTab() => IsResultsTabSelected = false;

    [RelayCommand]
    private async Task NewQuizAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var folderId = ResolveTargetFolderId();
            var id = await _shell.UseQuizServiceAsync(service => service.Create(folderId));
            ShowQuestionsTab();
            await RebuildTreeAsync(selectQuizId: id);
            await OpenQuizAsync(id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private async Task GenerateQuizAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            await _shell.ShowGenerateQuizAsync();
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private async Task NewFolderAsync()
    {
        try
        {
            var name = await MainViewModel.PromptTextAsync("Новая папка", "Название папки", string.Empty, "Название");
            if (name is null)
            {
                return;
            }

            var id = await _shell.UseFolderServiceAsync(service => service.Create(name));
            await RebuildTreeAsync(selectQuizId: SelectedEditor?.Id, selectFolderId: id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanRenameFolder))]
    private async Task RenameFolderAsync()
    {
        if (GetSingleSelectedFolder() is not FolderNodeViewModel folder)
        {
            return;
        }

        try
        {
            var name = await MainViewModel.PromptTextAsync("Переименовать папку", "Новое название", folder.Name, "Название");
            if (name is null)
            {
                return;
            }

            await _shell.UseFolderServiceAsync(service => service.Rename(folder.Id, name));
            await RebuildTreeAsync(selectQuizId: SelectedEditor?.Id, selectFolderId: folder.Id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanDeleteSelected))]
    private async Task DeleteSelectedAsync()
    {
        var (folderIds, quizIds) = ResolveDeleteSet();
        if (folderIds.Count == 0 && quizIds.Count == 0)
        {
            return;
        }

        try
        {
            var confirmed = await MainViewModel.ConfirmAsync("Удалить", BuildDeleteConfirmMessage());
            if (!confirmed)
            {
                return;
            }

            var openQuizId = SelectedEditor?.Id;
            var deletingOpenQuiz = openQuizId is Guid openId &&
                (quizIds.Contains(openId) || IsQuizInDeletedFolder(openId, folderIds));

            if (!deletingOpenQuiz)
            {
                await EnsureCurrentSavedAsync();
            }

            var historyQuizIds = CollectDeletedQuizIds(folderIds, quizIds);
            foreach (var quizId in quizIds)
            {
                await _shell.UseQuizServiceAsync(service => service.Delete(quizId));
            }

            foreach (var folderId in folderIds)
            {
                await _shell.UseFolderServiceAsync(service => service.Delete(folderId));
            }

            DiscardEditHistories(historyQuizIds);

            if (deletingOpenQuiz)
            {
                SelectedEditor = null;
            }

            _suppressSelectionHandler = true;
            try
            {
                SelectedNode = null;
                SetSelectedNodes([]);
            }
            finally
            {
                _suppressSelectionHandler = false;
            }

            await RebuildTreeAsync(selectQuizId: deletingOpenQuiz ? null : SelectedEditor?.Id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanExportPackage))]
    private async Task ExportPackageAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var (quizIds, folderNames) = ResolveExportSet();
            if (quizIds.Count == 0 && folderNames.Count == 0)
            {
                return;
            }

            var path = await MainViewModel.PickSavePackagePathAsync(SuggestExportFileName());
            if (path is null)
            {
                return;
            }

            var bytes = await _shell.UsePackageServiceAsync(service => service.Export(quizIds, folderNames));
            await File.WriteAllBytesAsync(path, bytes);
            NotifySuccess($"Экспортировано: {quizIds.Count}");
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanExportDocx))]
    private async Task ExportDocxAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var quiz = GetSingleSelectedQuiz();
            if (quiz is null)
            {
                return;
            }

            var path = await MainViewModel.PickSaveDocxPathAsync(SuggestDocxFileName(quiz));
            if (path is null)
            {
                return;
            }

            var bytes = await _shell.UseDocxExportServiceAsync(service => service.Export(quiz.Id));
            await File.WriteAllBytesAsync(path, bytes);
            NotifySuccess($"Экспортировано в Word: «{quiz.DisplayTitle}»");
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanCreateVariant))]
    private async Task CreateVariantAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var quiz = GetSingleSelectedQuiz();
            if (quiz is null)
            {
                return;
            }

            await _shell.ShowCreateVariantAsync(quiz.Id, quiz.DisplayTitle);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private async Task ImportPackageAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var path = await MainViewModel.PickOpenPackagePathAsync();
            if (path is null)
            {
                return;
            }

            await using var stream = File.OpenRead(path);
            var document = await _shell.UsePackageServiceAsync(service =>
                Task.FromResult(service.Read(stream)));
            var selection = await MainViewModel.ShowImportPackageAsync(document);
            if (selection is null)
            {
                return;
            }

            var result = await _shell.UsePackageServiceAsync(service => service.Import(document, selection));
            var firstQuizId = result.QuizIds.Count > 0 ? result.QuizIds[0] : (Guid?)null;
            await RebuildTreeAsync(selectQuizId: firstQuizId);
            if (firstQuizId is Guid quizId)
            {
                await OpenQuizAsync(quizId);
            }

            NotifySuccess($"Импортировано: {result.QuizIds.Count}");
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    public async Task MoveQuizByDragAsync(Guid quizId, Guid? folderId)
    {
        var quizNode = FindQuizNode(quizId);
        if (quizNode is null || quizNode.FolderId == folderId)
        {
            return;
        }

        try
        {
            await EnsureCurrentSavedAsync();
            await _shell.UseQuizServiceAsync(service => service.MoveToFolder(quizId, folderId));
            await RebuildTreeAsync(selectQuizId: quizId);
            if (SelectedEditor?.Id != quizId)
            {
                await OpenQuizAsync(quizId);
            }
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    private bool CanRenameFolder() => IsSingleFolderSelected;

    private void NotifySelectionDependentCommandsChanged()
    {
        OnPropertyChanged(nameof(IsSingleFolderSelected));
        OnPropertyChanged(nameof(IsSingleQuizSelected));
        RenameFolderCommand.NotifyCanExecuteChanged();
        ExportDocxCommand.NotifyCanExecuteChanged();
        CreateVariantCommand.NotifyCanExecuteChanged();
    }

    private bool CanDeleteSelected()
    {
        var (folderIds, quizIds) = ResolveDeleteSet();
        return folderIds.Count > 0 || quizIds.Count > 0;
    }

    private bool CanExportPackage()
    {
        var (quizIds, folderNames) = ResolveExportSet();
        return quizIds.Count > 0 || folderNames.Count > 0;
    }

    private bool CanExportDocx() => GetSingleSelectedQuiz() is not null;

    private bool CanCreateVariant() => GetSingleSelectedQuiz() is not null;

    private IReadOnlyList<ViewModelBase> EffectiveSelectedNodes
    {
        get
        {
            if (SelectedNodes.Count > 0)
            {
                return SelectedNodes;
            }

            return SelectedNode is null ? [] : [SelectedNode];
        }
    }

    private FolderNodeViewModel? GetSingleSelectedFolder() =>
        EffectiveSelectedNodes.Count == 1 && EffectiveSelectedNodes[0] is FolderNodeViewModel folder
            ? folder
            : null;

    private QuizNodeViewModel? GetSingleSelectedQuiz() =>
        EffectiveSelectedNodes.Count == 1 && EffectiveSelectedNodes[0] is QuizNodeViewModel quiz
            ? quiz
            : null;

    private (IReadOnlyList<Guid> FolderIds, IReadOnlyList<Guid> QuizIds) ResolveDeleteSet()
    {
        var folderIds = new HashSet<Guid>();
        var quizIds = new HashSet<Guid>();

        foreach (var node in EffectiveSelectedNodes)
        {
            switch (node)
            {
                case FolderNodeViewModel folder:
                    folderIds.Add(folder.Id);
                    break;
                case QuizNodeViewModel quiz:
                    quizIds.Add(quiz.Id);
                    break;
            }
        }

        quizIds.RemoveWhere(quizId =>
        {
            var node = FindQuizNode(quizId);
            return node?.FolderId is Guid folderId && folderIds.Contains(folderId);
        });

        return (folderIds.ToList(), quizIds.ToList());
    }

    private List<Guid> CollectDeletedQuizIds(
        IReadOnlyList<Guid> folderIds,
        IReadOnlyList<Guid> quizIds)
    {
        var ids = new HashSet<Guid>(quizIds);
        foreach (var folderId in folderIds)
        {
            var folder = FindFolderNode(folderId);
            if (folder is null)
            {
                continue;
            }

            foreach (var quiz in folder.Quizzes)
            {
                ids.Add(quiz.Id);
            }
        }

        return ids.ToList();
    }

    private string BuildDeleteConfirmMessage()
    {
        var selected = EffectiveSelectedNodes;
        if (selected.Count == 1 && selected[0] is FolderNodeViewModel folder)
        {
            return $"Удалить папку «{folder.Name}» и все тесты в ней?";
        }

        if (selected.Count == 1 && selected[0] is QuizNodeViewModel quiz)
        {
            return $"Удалить тест «{quiz.DisplayTitle}»?";
        }

        return "Удалить выбранные элементы? Папки и тесты будут удалены безвозвратно.";
    }

    private bool IsQuizInDeletedFolder(Guid quizId, IReadOnlyList<Guid> folderIds)
    {
        if (folderIds.Count == 0)
        {
            return false;
        }

        var node = FindQuizNode(quizId);
        return node?.FolderId is Guid folderId && folderIds.Contains(folderId);
    }

    private (IReadOnlyList<Guid> QuizIds, IReadOnlyList<string> FolderNames) ResolveExportSet()
    {
        var quizIds = new HashSet<Guid>();
        var folderNames = new List<string>();

        foreach (var node in EffectiveSelectedNodes)
        {
            switch (node)
            {
                case QuizNodeViewModel quiz:
                    quizIds.Add(quiz.Id);
                    break;
                case FolderNodeViewModel folder:
                    folderNames.Add(folder.Name);
                    foreach (var nested in folder.Quizzes)
                    {
                        quizIds.Add(nested.Id);
                    }

                    break;
            }
        }

        return (quizIds.ToList(), folderNames.Distinct(StringComparer.Ordinal).ToList());
    }

    private string SuggestExportFileName()
    {
        var selected = EffectiveSelectedNodes;
        if (selected.Count == 1 && selected[0] is QuizNodeViewModel quiz)
        {
            return SanitizeFileName(quiz.DisplayTitle) + ".sidquiz";
        }

        if (selected.Count == 1 && selected[0] is FolderNodeViewModel folder)
        {
            return SanitizeFileName(folder.Name) + ".sidquiz";
        }

        return "quizzes.sidquiz";
    }

    private static string SuggestDocxFileName(QuizNodeViewModel quiz) =>
        SanitizeFileName(quiz.DisplayTitle) + ".docx";

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? "quiz" : cleaned;
    }

    public Guid? GetTargetFolderId() => ResolveTargetFolderId();

    private Guid? ResolveTargetFolderId()
    {
        var selected = EffectiveSelectedNodes;
        if (selected.Count == 0)
        {
            return null;
        }

        var selectedSet = selected.ToHashSet();
        var lowest = EnumerateTreeNodesInDisplayOrder()
            .LastOrDefault(selectedSet.Contains);

        // Ignore stale selection left over after tree rebuild/delete (nodes no longer in TreeRoots).
        if (lowest is null)
        {
            return null;
        }

        return lowest switch
        {
            FolderNodeViewModel folder => folder.Id,
            QuizNodeViewModel quiz => quiz.FolderId,
            _ => null
        };
    }

    private IEnumerable<ViewModelBase> EnumerateTreeNodesInDisplayOrder()
    {
        foreach (var root in TreeRoots)
        {
            yield return root;

            if (root is FolderNodeViewModel folder)
            {
                foreach (var quiz in folder.Quizzes)
                {
                    yield return quiz;
                }
            }
        }
    }

    private async Task RebuildTreeAsync(Guid? selectQuizId = null, Guid? selectFolderId = null)
    {
        var expanded = TreeRoots
            .OfType<FolderNodeViewModel>()
            .ToDictionary(folder => folder.Id, folder => folder.IsExpanded);

        var folders = await _shell.UseFolderServiceAsync(service => service.List());
        var quizzes = await _shell.UseQuizServiceAsync(service => service.ListLibrary());

        var folderNodes = folders
            .OrderBy(folder => folder.Name, QuizTitleComparer)
            .Select(folder =>
            {
                var node = new FolderNodeViewModel(folder.Id, folder.Name)
                {
                    IsExpanded = expanded.GetValueOrDefault(folder.Id, true)
                };
                return node;
            })
            .ToDictionary(folder => folder.Id);

        foreach (var quiz in quizzes
                     .Where(item => item.FolderId is Guid folderId && folderNodes.ContainsKey(folderId))
                     .OrderBy(item => item, QuizLibraryEntryTitleComparer))
        {
            folderNodes[quiz.FolderId!.Value].Quizzes.Add(new QuizNodeViewModel(quiz));
        }

        var roots = new List<ViewModelBase>();
        roots.AddRange(folderNodes.Values);
        roots.AddRange(
            quizzes
                .Where(quiz => quiz.FolderId is null)
                .OrderBy(quiz => quiz, QuizLibraryEntryTitleComparer)
                .Select(quiz => new QuizNodeViewModel(quiz)));

        _suppressSelectionHandler = true;
        try
        {
            TreeRoots.Clear();
            foreach (var root in roots)
            {
                TreeRoots.Add(root);
            }

            // Tree rebuild replaces node instances; keep SelectedNodes in sync so create/generate
            // cannot target a folder/quiz that no longer exists (e.g. after deleting the only folder).
            ViewModelBase? target = null;
            if (selectQuizId is Guid quizId)
            {
                target = FindQuizNode(quizId);
                if (target is QuizNodeViewModel quiz && quiz.FolderId is Guid parentFolderId)
                {
                    var folder = TreeRoots.OfType<FolderNodeViewModel>()
                        .FirstOrDefault(item => item.Id == parentFolderId);
                    if (folder is not null)
                    {
                        folder.IsExpanded = true;
                    }
                }
            }
            else if (selectFolderId is Guid folderId && folderNodes.TryGetValue(folderId, out var folderNode))
            {
                target = folderNode;
            }

            SelectedNode = target;
            SetSelectedNodes(target is null ? [] : [target]);
        }
        finally
        {
            _suppressSelectionHandler = false;
        }
    }

    private FolderNodeViewModel? FindFolderNode(Guid folderId) =>
        TreeRoots.OfType<FolderNodeViewModel>().FirstOrDefault(folder => folder.Id == folderId);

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

    private sealed class DebounceGate
    {
        private CancellationTokenSource? _cts;

        public async Task RunAsync(Func<CancellationToken, Task> action)
        {
            if (_cts is not null)
            {
                await _cts.CancelAsync();
                _cts.Dispose();
            }

            var cts = new CancellationTokenSource();
            _cts = cts;
            await action(cts.Token);
        }
    }
}
