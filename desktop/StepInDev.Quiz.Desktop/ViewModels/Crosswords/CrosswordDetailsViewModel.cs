using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Desktop;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class CrosswordDetailsViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;
    private readonly CrosswordWorkspaceViewModel _workspace;
    private readonly DebouncedSaveController _save;
    private bool _suppressTitle;
    private bool _dirty;
    private int _editVersion;
    private string _savedTitle;

    public CrosswordDetailsViewModel(
        MainViewModel shell,
        CrosswordWorkspaceViewModel workspace,
        CrosswordDetails details)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(details);

        _shell = shell;
        _workspace = workspace;
        _save = new DebouncedSaveController(shell, workspace.NotifyError, TimeSpan.FromMilliseconds(300));
        Id = details.Id;
        Layout = details.Layout;
        _savedTitle = details.Title;
        _suppressTitle = true;
        Title = details.Title;
        Code = details.Code;
        _suppressTitle = false;
        Preview = new CrosswordPreviewViewModel();
        Preview.ApplyLayout(details.Layout);
    }

    public CrosswordDetailsViewModel(
        MainViewModel shell,
        CrosswordWorkspaceViewModel workspace,
        BuiltInCrossword builtIn)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(builtIn);

        _shell = shell;
        _workspace = workspace;
        _save = new DebouncedSaveController(shell, workspace.NotifyError, TimeSpan.FromMilliseconds(300));
        IsBuiltIn = true;
        BuiltInId = builtIn.Id;
        GradeLabel = BuiltInCrosswords.GradeLabel(builtIn.Grade);
        Source = builtIn.Source;
        Layout = builtIn.Layout;
        _savedTitle = builtIn.Title;
        _suppressTitle = true;
        Title = builtIn.Title;
        Code = builtIn.Code;
        _suppressTitle = false;
        Preview = new CrosswordPreviewViewModel();
        Preview.ApplyLayout(builtIn.Layout);
    }

    internal Func<string, Task<bool>>? CopyTextAsync { get; set; }

    internal Func<string, Task>? OpenUriAsync { get; set; }

    internal Func<string, string, Task<bool>> ConfirmAsync { get; set; } = ShellDialogs.ConfirmAsync;

    public Guid Id { get; }

    public bool IsBuiltIn { get; }

    public bool IsCustom => !IsBuiltIn;

    public string? BuiltInId { get; }

    public string GradeLabel { get; } = string.Empty;

    public string Source { get; } = string.Empty;

    public string BuiltInBannerText => IsBuiltIn
        ? $"Встроенный кроссворд (только чтение) · {Source}"
        : string.Empty;

    public CrosswordLayout Layout { get; }

    public CrosswordPreviewViewModel Preview { get; }

    [ObservableProperty]
    public partial string Title { get; set; }

    [ObservableProperty]
    public partial string Code { get; set; }

    partial void OnTitleChanged(string value)
    {
        if (_suppressTitle || IsBuiltIn)
        {
            return;
        }

        _editVersion++;
        _dirty = true;
        _workspace.UpdateItemTitleAndReorder(Id, value);
        _ = _save.SaveDebouncedAsync(PersistNowAsync);
    }

    public async Task SaveQuietAsync()
    {
        if (IsBuiltIn || !_dirty)
        {
            return;
        }

        await _save.SaveNowAsync(PersistNowAsync);
    }

    public void Detach()
    {
        _save.CancelPending();
    }

    internal void ResumeAutosave()
    {
        if (!_dirty)
        {
            return;
        }

        _ = _save.SaveDebouncedAsync(PersistNowAsync);
    }

    [RelayCommand]
    private Task CopyCodeAsync() =>
        TakeCodeShareActions.CopyTextAsync(
            Code,
            CopyTextAsync,
            _workspace.NotifySuccess,
            "Код скопирован");

    [RelayCommand]
    private Task CopyCrosswordUrlAsync() =>
        TakeCodeShareActions.CopyTakeUrlAsync(
            _shell.SelectedUrl,
            Code,
            "Нет адреса для кроссворда",
            _workspace.NotifyWarning,
            _workspace.NotifySuccess,
            CopyTextAsync);

    [RelayCommand]
    private Task TakeInBrowserAsync() =>
        TakeCodeShareActions.OpenTakeUrlAsync(
            _shell.SelectedUrl,
            Code,
            "Нет адреса для кроссворда",
            _workspace.NotifyWarning,
            _workspace.NotifyError,
            OpenUriAsync);

    [RelayCommand]
    private async Task ExportDocxAsync() =>
        await _workspace.ExportDocxCoreAsync(Title, Layout);

    [RelayCommand]
    private async Task DuplicateToMyCrosswordsAsync()
    {
        if (!IsBuiltIn)
        {
            return;
        }

        await _workspace.DuplicateBuiltInCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private async Task RegenerateCodeAsync()
    {
        if (IsBuiltIn)
        {
            return;
        }

        var confirmed = await ConfirmAsync(
            "Сменить код",
            "Адрес кроссворда изменится. Старая ссылка перестанет работать. Продолжить?");
        if (!confirmed)
        {
            return;
        }

        try
        {
            await SaveQuietAsync();
            var code = await _shell.Services.For<ICrosswordService>().UseAsync(service => service.RegenerateCode(Id));
            Code = code;
            _workspace.NotifySuccess("Код обновлён");
        }
        catch (QuizSaveException)
        {
            // Already reported by the editor save indicator/toast.
        }
        catch (Exception ex)
        {
            _workspace.NotifyError(ExceptionText.Format(ex));
        }
    }

    private async Task PersistNowAsync(CancellationToken cancellationToken)
    {
        var editVersion = _editVersion;
        var title = Title;
        try
        {
            await _shell.Services.For<ICrosswordService>().UseAsync(service => service.Rename(Id, title, cancellationToken));
            cancellationToken.ThrowIfCancellationRequested();
            if (editVersion == _editVersion)
            {
                _dirty = false;
                _savedTitle = title.Trim();
            }

            _workspace.MarkCrosswordSaved(Id);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception) when (editVersion == _editVersion)
        {
            _workspace.UpdateItemTitleAndReorder(Id, _savedTitle);
            throw;
        }
    }
}
