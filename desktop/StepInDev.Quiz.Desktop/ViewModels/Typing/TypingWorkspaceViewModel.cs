using System.Collections.ObjectModel;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class TypingWorkspaceViewModel : ViewModelBase
{
    private readonly TypingWorkspaceLibrary _library = new();
    private readonly TypingWorkspaceMutations _mutations;
    private TypingTextEditorViewModel? _editor;
    private TypingCatalogSettingsViewModel? _catalog;
    private bool _suppressSelection;

    public TypingWorkspaceViewModel(MainViewModel shell)
    {
        Shell = shell;
        _mutations = new TypingWorkspaceMutations(this);
    }

    public MainViewModel Shell { get; }

    internal TypingTextEditorViewModel? Editor => _editor;

    internal Func<string, string, string, string, Task<string?>> PromptTextAsync { get; set; } =
        ShellDialogs.PromptTextAsync;

    internal Func<string, string, Task<bool>> ConfirmAsync { get; set; } = ShellDialogs.ConfirmAsync;

    internal Func<Task<string?>>? PickOpenTxtPathAsync { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearchText))]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial TypingLanguage? SelectedLanguageFilter { get; set; }

    [ObservableProperty]
    public partial string CatalogCode { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsCatalogSelected { get; set; }

    [ObservableProperty]
    public partial ViewModelBase? SelectedRightPane { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustomTextSelected))]
    [NotifyPropertyChangedFor(nameof(IsBuiltInTextSelected))]
    [NotifyPropertyChangedFor(nameof(IsFolderSelected))]
    [NotifyPropertyChangedFor(nameof(SelectedCustomNode))]
    [NotifyPropertyChangedFor(nameof(SelectedBuiltInNode))]
    public partial TypingTreeNodeViewModel? SelectedNode { get; set; }

    [ObservableProperty]
    public partial bool IsCustomSectionExpanded { get; set; } = true;

    [ObservableProperty]
    public partial bool IsBuiltInSectionExpanded { get; set; } = true;

    [ObservableProperty]
    public partial int CustomItemCount { get; private set; }

    [ObservableProperty]
    public partial int BuiltInItemCount { get; private set; }

    public bool HasSearchText => !string.IsNullOrWhiteSpace(SearchText);

    public bool IsFilterAll => SelectedLanguageFilter is null;

    public bool IsFilterRu => SelectedLanguageFilter == TypingLanguage.Ru;

    public bool IsFilterEn => SelectedLanguageFilter == TypingLanguage.En;

    public bool IsFilterBe => SelectedLanguageFilter == TypingLanguage.Be;

    public bool IsCustomTextSelected => SelectedNode is TypingCustomTextNodeViewModel;

    public bool IsBuiltInTextSelected => SelectedNode is TypingBuiltInTextNodeViewModel;

    public bool IsFolderSelected => SelectedNode is TypingFolderNodeViewModel;

    public bool HasCustomNodes => CustomNodes.Count > 0;

    public bool HasBuiltInNodes => BuiltInNodes.Count > 0;

    public bool HasNoSearchResults => HasSearchText && !HasCustomNodes && !HasBuiltInNodes;

    public bool ShowCustomEmptyState => !HasSearchText && !HasCustomNodes;

    public bool ShowCustomSection => !HasNoSearchResults && (!HasSearchText || HasCustomNodes);

    public bool ShowBuiltInSection => !HasNoSearchResults && (!HasSearchText || HasBuiltInNodes);

    public bool ShowSectionDivider => ShowCustomSection && ShowBuiltInSection;

    public TypingTreeNodeViewModel? SelectedCustomNode =>
        SelectedNode is TypingCustomTextNodeViewModel or TypingFolderNodeViewModel ? SelectedNode : null;

    public TypingTreeNodeViewModel? SelectedBuiltInNode =>
        SelectedNode is TypingBuiltInTextNodeViewModel ? SelectedNode : null;

    public ObservableCollection<TypingTreeNodeViewModel> CustomNodes { get; } = [];

    public ObservableCollection<TypingTreeNodeViewModel> BuiltInNodes { get; } = [];

    public ObservableCollection<TypingFolderSummary> Folders { get; } = [];

    public TypingCustomTextNodeViewModel? FindCustomNode(Guid id) =>
        TypingWorkspaceLibrary.FindCustom(CustomNodes, id);

    public TypingBuiltInTextNodeViewModel? FindBuiltInNode(string id) =>
        TypingWorkspaceLibrary.FindBuiltIn(BuiltInNodes, id);

    public TypingFolderNodeViewModel? FindFolderNode(Guid id) =>
        TypingWorkspaceLibrary.FindFolder(CustomNodes, id);

    internal int CountTextsInFolder(Guid folderId) =>
        _library.Custom.Count(item => item.FolderId == folderId);

    public async Task LoadAsync()
    {
        try
        {
            await Shell.EnsureTreePaneWidthLoadedAsync();
            var settings = await Shell.Services.For<ITypingCatalogService>().UseAsync(service => service.GetSettings());
            CatalogCode = settings.Code;
            _library.Replace(
                await Shell.Services.For<ITypingFolderService>().UseAsync(service => service.List()),
                await Shell.Services.For<ITypingTextService>().UseAsync(service => service.ListLibrary()),
                await Shell.Services.For<IBuiltInTypingTexts>().UseAsync(texts => Task.FromResult(texts.All)));
            _library.RefreshMoveTargets(Folders);
            RebuildLists();
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    public async Task EnsureCurrentSavedAsync()
    {
        if (_editor is not null)
        {
            await _editor.SaveQuietAsync();
        }

        if (_catalog is not null && IsCatalogSelected)
        {
            await _catalog.SaveQuietAsync();
        }
    }

    public void NotifySuccess(string message) =>
        Shell.Notifier.Show(message, NotificationType.Success);

    public void NotifyWarning(string message) =>
        Shell.Notifier.Show(message, NotificationType.Warning);

    public void NotifyError(string message) =>
        Shell.Notifier.Show(message, NotificationType.Error);

    public void NotifyCaughtError(Exception ex) => Shell.NotifyCaughtError(ex);

    internal void MarkTextSaved(Guid textId)
    {
        Shell.MarkSaved();
        if (_editor is null)
        {
            return;
        }

        var updated = _library.MarkSaved(textId, _editor);
        if (updated is null)
        {
            return;
        }

        if (!HasSearchText
            && (SelectedLanguageFilter is null || SelectedLanguageFilter == updated.Language)
            && FindCustomNode(textId) is { } existingNode)
        {
            existingNode.Apply(updated);
            return;
        }

        RebuildCustomList();
    }

    internal void SyncEditorRow(TypingTextEditorViewModel editor) =>
        _library.SyncEditorRow(CustomNodes, editor);

    internal void ClearEditorPane()
    {
        DetachEditor();
        SelectedRightPane = null;
        Shell.ResetSaveStatus();
    }

    [RelayCommand]
    private async Task SelectCatalogAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            DetachEditor();
            IsCatalogSelected = true;
            _suppressSelection = true;
            SelectedNode = null;
            _suppressSelection = false;
            _catalog ??= new TypingCatalogSettingsViewModel(Shell, this);
            await _catalog.LoadAsync();
            SelectedRightPane = _catalog;
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private void FilterAll() => SetFilter(null);

    [RelayCommand]
    private void FilterRu() => SetFilter(TypingLanguage.Ru);

    [RelayCommand]
    private void FilterEn() => SetFilter(TypingLanguage.En);

    [RelayCommand]
    private void FilterBe() => SetFilter(TypingLanguage.Be);

    [RelayCommand]
    private void ClearSearch() => SearchText = string.Empty;

    [RelayCommand]
    private Task NewTextAsync() => RunMutationAsync(_mutations.NewTextAsync);

    [RelayCommand]
    private Task NewFolderAsync() => RunMutationAsync(_mutations.NewFolderAsync);

    [RelayCommand]
    private Task ImportTxtAsync() => RunMutationAsync(_mutations.ImportTxtAsync);

    [RelayCommand]
    private Task RenameFolderAsync() => RunMutationAsync(_mutations.RenameFolderAsync);

    [RelayCommand]
    private Task DeleteSelectedAsync() => RunMutationAsync(_mutations.DeleteSelectedAsync);

    [RelayCommand]
    internal Task DuplicateSelectedAsync() => RunMutationAsync(_mutations.DuplicateSelectedAsync);

    [RelayCommand]
    private Task MoveSelectedToRootAsync() => RunMutationAsync(() => _mutations.MoveSelectedAsync(null));

    [RelayCommand]
    private Task MoveSelectedToFolderAsync(Guid folderId) =>
        RunMutationAsync(() => _mutations.MoveSelectedAsync(folderId));

    [RelayCommand]
    private async Task ExportSelectedAsync()
    {
        if (_editor is not null)
        {
            await _editor.ExportTxtCommand.ExecuteAsync(null);
        }
    }

    [RelayCommand]
    private async Task CopySelectedCodeAsync()
    {
        if (_editor is not null)
        {
            await _editor.CopyCodeCommand.ExecuteAsync(null);
        }
    }

    partial void OnSearchTextChanged(string value) => RebuildLists();

    partial void OnSelectedLanguageFilterChanged(TypingLanguage? value)
    {
        OnPropertyChanged(nameof(IsFilterAll));
        OnPropertyChanged(nameof(IsFilterRu));
        OnPropertyChanged(nameof(IsFilterEn));
        OnPropertyChanged(nameof(IsFilterBe));
        RebuildLists();
    }

    partial void OnSelectedNodeChanged(TypingTreeNodeViewModel? value)
    {
        if (_suppressSelection)
        {
            return;
        }

        RevealSelection(value);
        if (value is TypingCustomTextNodeViewModel custom)
        {
            _ = OpenCustomAsync(custom.Id);
        }
        else if (value is TypingBuiltInTextNodeViewModel builtIn)
        {
            _ = OpenBuiltInAsync(builtIn);
        }
    }

    internal void SelectFolder(Guid id)
    {
        if (FindFolderNode(id) is null && HasSearchText)
        {
            SearchText = string.Empty;
        }

        if (FindFolderNode(id) is { } folder)
        {
            SelectedNode = folder;
        }
    }

    internal async Task OpenCustomAsync(Guid id)
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var details = await Shell.Services.For<ITypingTextService>().UseAsync(service => service.GetById(id));
            DetachEditor();
            IsCatalogSelected = false;
            _editor = new TypingTextEditorViewModel(Shell, this, details);
            SelectedRightPane = _editor;
            _suppressSelection = true;
            SelectedNode = FindCustomNode(id);
            _suppressSelection = false;
            RevealSelection(SelectedNode);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
            RestoreSelectionToOpenEditor();
        }
    }

    private void SetFilter(TypingLanguage? language) => SelectedLanguageFilter = language;

    private async Task RunMutationAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    private async Task OpenBuiltInAsync(TypingBuiltInTextNodeViewModel node)
    {
        try
        {
            await EnsureCurrentSavedAsync();
            DetachEditor();
            IsCatalogSelected = false;
            var text = new BuiltInTypingText(node.Id, node.Code, node.Title, node.Language, node.Category, node.Body);
            _editor = new TypingTextEditorViewModel(Shell, this, text);
            SelectedRightPane = _editor;
            RevealSelection(node);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
            RestoreSelectionToOpenEditor();
        }
    }

    private void RestoreSelectionToOpenEditor()
    {
        if (_editor is null)
        {
            return;
        }

        _suppressSelection = true;
        SelectedNode = _editor.IsCustom
            ? FindCustomNode(_editor.Id)
            : FindBuiltInNode(_editor.BuiltInId ?? string.Empty);
        _suppressSelection = false;
        RevealSelection(SelectedNode);
    }

    private void RevealSelection(TypingTreeNodeViewModel? node)
    {
        TypingWorkspaceLibrary.Reveal(CustomNodes, BuiltInNodes, node);
        if (node is TypingCustomTextNodeViewModel or TypingFolderNodeViewModel)
        {
            IsCustomSectionExpanded = true;
        }
        else if (node is TypingBuiltInTextNodeViewModel)
        {
            IsBuiltInSectionExpanded = true;
        }
    }

    private void DetachEditor()
    {
        _editor?.Detach();
        _editor = null;
    }

    private void RebuildLists()
    {
        var leavingSearch = _library.WasSearching && string.IsNullOrWhiteSpace(SearchText);
        _suppressSelection = true;
        SelectedNode = _library.Rebuild(
            CustomNodes, BuiltInNodes, SelectedLanguageFilter, SearchText, SelectedNode);
        _suppressSelection = false;
        if (leavingSearch)
        {
            RevealSelection(SelectedNode);
        }
        CustomItemCount = _library.LastCounts.CustomTextCount;
        BuiltInItemCount = _library.LastCounts.BuiltInTextCount;
        NotifyListStateChanged();
    }

    private void RebuildCustomList()
    {
        _suppressSelection = true;
        SelectedNode = _library.RebuildCustom(
            CustomNodes, BuiltInNodes, SelectedLanguageFilter, SearchText, SelectedNode);
        _suppressSelection = false;
        CustomItemCount = _library.LastCounts.CustomTextCount;
        NotifyListStateChanged();
    }

    private void NotifyListStateChanged()
    {
        OnPropertyChanged(nameof(HasCustomNodes));
        OnPropertyChanged(nameof(HasBuiltInNodes));
        OnPropertyChanged(nameof(HasNoSearchResults));
        OnPropertyChanged(nameof(ShowCustomEmptyState));
        OnPropertyChanged(nameof(ShowCustomSection));
        OnPropertyChanged(nameof(ShowBuiltInSection));
        OnPropertyChanged(nameof(ShowSectionDivider));
        OnPropertyChanged(nameof(SelectedCustomNode));
        OnPropertyChanged(nameof(SelectedBuiltInNode));
    }
}
