using System.Collections.ObjectModel;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class TypingWorkspaceViewModel : ViewModelBase
{
    private readonly TypingWorkspaceLibrary _library = new();
    private TypingTextEditorViewModel? _editor;
    private TypingCatalogSettingsViewModel? _catalog;
    private bool _suppressSelection;

    public TypingWorkspaceViewModel(MainViewModel shell)
    {
        Shell = shell;
    }

    private MainViewModel Shell { get; }

    internal Func<string, string, string, string, Task<string?>> PromptTextAsync { get; set; } =
        ShellDialogs.PromptTextAsync;

    internal Func<string, string, Task<bool>> ConfirmAsync { get; set; } = ShellDialogs.ConfirmAsync;

    internal Func<Task<string?>>? PickOpenTxtPathAsync { get; set; }

    [ObservableProperty]
    public partial double TreePaneWidth { get; set; } = UiPreferences.DefaultTreePaneWidth;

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
    public partial TypingTreeNodeViewModel? SelectedNode { get; set; }

    public bool HasSearchText => !string.IsNullOrWhiteSpace(SearchText);

    public bool IsFilterAll => SelectedLanguageFilter is null;

    public bool IsFilterRu => SelectedLanguageFilter == TypingLanguage.Ru;

    public bool IsFilterEn => SelectedLanguageFilter == TypingLanguage.En;

    public bool IsFilterBe => SelectedLanguageFilter == TypingLanguage.Be;

    public bool IsCustomTextSelected => SelectedNode is TypingCustomTextNodeViewModel;

    public bool IsBuiltInTextSelected => SelectedNode is TypingBuiltInTextNodeViewModel;

    public bool IsFolderSelected => SelectedNode is TypingFolderNodeViewModel;

    public ObservableCollection<TypingTreeNodeViewModel> CustomNodes { get; } = [];

    public ObservableCollection<TypingTreeNodeViewModel> BuiltInNodes { get; } = [];

    public ObservableCollection<TypingFolderSummary> Folders { get; } = [];

    public async Task LoadAsync()
    {
        try
        {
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

    public void NotifyCaughtError(Exception ex) =>
        NotifyError(ExceptionText.Format(ex));

    internal void MarkTextSaved(Guid textId)
    {
        Shell.MarkSaved();
        if (_editor is not null)
        {
            _library.MarkSaved(textId, _editor);
            RebuildLists();
        }
    }

    internal void SyncEditorRow(TypingTextEditorViewModel editor) =>
        TypingWorkspaceLibrary.SyncEditorRow(CustomNodes, editor);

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
    private async Task NewTextAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var language = SelectedLanguageFilter ?? TypingLanguage.Ru;
            var folderId = SelectedNode is TypingFolderNodeViewModel folder ? folder.Id : (Guid?)null;
            var id = await Shell.Services.For<ITypingTextService>().UseAsync(service =>
                service.Create(string.Empty, language, string.Empty, folderId));
            await LoadAsync();
            await OpenCustomAsync(id);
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
            var name = await PromptTextAsync("Новая папка", "Название папки", string.Empty, "Название");
            if (name is null)
            {
                return;
            }

            await Shell.Services.For<ITypingFolderService>().UseAsync(service => service.Create(name));
            await LoadAsync();
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private async Task ImportTxtAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var path = PickOpenTxtPathAsync is not null
                ? await PickOpenTxtPathAsync()
                : await ShellDialogs.PickOpenTxtPathAsync();
            if (path is null)
            {
                return;
            }

            var info = new FileInfo(path);
            if (info.Length > TypingLimits.MaxTextFileBytes)
            {
                throw new InvalidTypingTextException("Файл не должен превышать 256 КБ.");
            }

            var body = await File.ReadAllTextAsync(path);
            var title = Path.GetFileNameWithoutExtension(path);
            var language = SelectedLanguageFilter ?? TypingLanguage.Ru;
            var folderId = SelectedNode is TypingFolderNodeViewModel folder ? folder.Id : (Guid?)null;
            var id = await Shell.Services.For<ITypingTextService>().UseAsync(service =>
                service.Create(title, language, body, folderId));
            await LoadAsync();
            await OpenCustomAsync(id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private async Task RenameFolderAsync()
    {
        if (SelectedNode is not TypingFolderNodeViewModel folder)
        {
            return;
        }

        try
        {
            var name = await PromptTextAsync("Переименовать папку", "Новое название", folder.Name, "Название");
            if (name is null)
            {
                return;
            }

            await Shell.Services.For<ITypingFolderService>().UseAsync(service => service.Rename(folder.Id, name));
            await LoadAsync();
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private async Task DeleteSelectedAsync()
    {
        try
        {
            if (SelectedNode is TypingFolderNodeViewModel folder)
            {
                var confirmed = await ConfirmAsync(
                    "Удалить папку",
                    $"Папка «{folder.Name}» и тексты в ней будут удалены. Продолжить?");
                if (!confirmed)
                {
                    return;
                }

                await EnsureCurrentSavedAsync();
                await Shell.Services.For<ITypingFolderService>().UseAsync(service => service.Delete(folder.Id));
                DetachEditor();
                SelectedRightPane = null;
                await LoadAsync();
                return;
            }

            if (SelectedNode is TypingCustomTextNodeViewModel text)
            {
                var confirmed = await ConfirmAsync(
                    "Удалить текст",
                    $"Текст «{text.DisplayTitle}» будет удалён. Продолжить?");
                if (!confirmed)
                {
                    return;
                }

                await EnsureCurrentSavedAsync();
                await Shell.Services.For<ITypingTextService>().UseAsync(service => service.Delete(text.Id));
                DetachEditor();
                SelectedRightPane = null;
                await LoadAsync();
            }
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    internal async Task DuplicateSelectedAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            Guid id;
            if (SelectedNode is TypingBuiltInTextNodeViewModel builtIn)
            {
                id = await Shell.Services.For<ITypingTextService>().UseAsync(service =>
                    service.DuplicateBuiltIn(builtIn.Id, folderId: null));
            }
            else if (_editor is { IsBuiltIn: false })
            {
                id = await Shell.Services.For<ITypingTextService>().UseAsync(service =>
                    service.Create(_editor.Title, _editor.Language, _editor.Body, folderId: null));
            }
            else if (_editor is { IsBuiltIn: true, BuiltInId: { } builtInId })
            {
                id = await Shell.Services.For<ITypingTextService>().UseAsync(service =>
                    service.DuplicateBuiltIn(builtInId, folderId: null));
            }
            else
            {
                return;
            }

            await LoadAsync();
            await OpenCustomAsync(id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private Task MoveSelectedToRootAsync() => MoveSelectedAsync(null);

    [RelayCommand]
    private Task MoveSelectedToFolderAsync(Guid folderId) => MoveSelectedAsync(folderId);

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
        OnPropertyChanged(nameof(IsCustomTextSelected));
        OnPropertyChanged(nameof(IsBuiltInTextSelected));
        OnPropertyChanged(nameof(IsFolderSelected));
        if (_suppressSelection)
        {
            return;
        }

        if (value is TypingCustomTextNodeViewModel custom)
        {
            _ = OpenCustomAsync(custom.Id);
        }
        else if (value is TypingBuiltInTextNodeViewModel builtIn)
        {
            _ = OpenBuiltInAsync(builtIn);
        }
    }

    private void SetFilter(TypingLanguage? language) => SelectedLanguageFilter = language;

    private async Task OpenCustomAsync(Guid id)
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
            SelectedNode = TypingWorkspaceLibrary.FindCustom(CustomNodes, id);
            _suppressSelection = false;
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
            RestoreSelectionToOpenEditor();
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
            ? TypingWorkspaceLibrary.FindCustom(CustomNodes, _editor.Id)
            : BuiltInNodes.OfType<TypingBuiltInTextNodeViewModel>()
                .FirstOrDefault(node => node.Id == _editor.BuiltInId);
        _suppressSelection = false;
    }

    private void DetachEditor()
    {
        _editor?.Detach();
        _editor = null;
    }

    private async Task MoveSelectedAsync(Guid? folderId)
    {
        if (SelectedNode is not TypingCustomTextNodeViewModel text)
        {
            return;
        }

        try
        {
            await EnsureCurrentSavedAsync();
            await Shell.Services.For<ITypingTextService>().UseAsync(service =>
                service.MoveToFolder(text.Id, folderId));
            await LoadAsync();
            await OpenCustomAsync(text.Id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    private void RebuildLists()
    {
        _suppressSelection = true;
        SelectedNode = _library.Rebuild(
            CustomNodes,
            BuiltInNodes,
            SelectedLanguageFilter,
            SearchText,
            SelectedNode);
        _suppressSelection = false;
        OnPropertyChanged(nameof(IsCustomTextSelected));
        OnPropertyChanged(nameof(IsBuiltInTextSelected));
        OnPropertyChanged(nameof(IsFolderSelected));
    }
}
