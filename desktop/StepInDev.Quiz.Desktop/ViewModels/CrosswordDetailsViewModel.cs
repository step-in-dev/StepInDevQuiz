using System.Diagnostics;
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
    private readonly DebounceGate _saveGate = new();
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

    internal Func<string, Task>? CopyTextAsync { get; set; }

    internal Func<string, Task>? OpenUriAsync { get; set; }

    internal Func<string, string, Task<bool>> ConfirmAsync { get; set; } = ShellDialogs.ConfirmAsync;

    public Guid Id { get; }

    public CrosswordLayout Layout { get; }

    public CrosswordPreviewViewModel Preview { get; }

    [ObservableProperty]
    public partial string Title { get; set; }

    [ObservableProperty]
    public partial string Code { get; set; }

    partial void OnTitleChanged(string value)
    {
        if (_suppressTitle)
        {
            return;
        }

        _editVersion++;
        _dirty = true;
        _workspace.UpdateItemTitleAndReorder(Id, value);
        _ = SaveDebouncedAsync();
    }

    public async Task SaveQuietAsync()
    {
        if (!_dirty)
        {
            return;
        }

        try
        {
            _shell.BeginSaving();
            await _saveGate.RunAsync(PersistNowAsync);
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            _shell.MarkSaveFailed(ex);
            _workspace.NotifyCaughtError(ex);
            throw new QuizSaveException(ex);
        }
    }

    public void Detach()
    {
        _saveGate.CancelPending();
    }

    private async Task SaveDebouncedAsync()
    {
        try
        {
            _shell.BeginSaving();
            await _saveGate.RunAsync(async cancellationToken =>
            {
                await Task.Delay(300, cancellationToken);
                await PersistNowAsync(cancellationToken);
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            _shell.MarkSaveFailed(ex);
            _workspace.NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private async Task CopyCodeAsync()
    {
        if (string.IsNullOrWhiteSpace(Code))
        {
            return;
        }

        var copy = CopyTextAsync ?? ShellDialogs.CopyTextToClipboardAsync;
        await copy(Code);
        _workspace.NotifySuccess("Код скопирован");
    }

    [RelayCommand]
    private async Task CopyCrosswordUrlAsync()
    {
        if (!TryBuildTakeUrl(out var url))
        {
            return;
        }

        var copy = CopyTextAsync ?? ShellDialogs.CopyTextToClipboardAsync;
        await copy(url);
        _workspace.NotifySuccess("Адрес скопирован");
    }

    [RelayCommand]
    private async Task TakeInBrowserAsync()
    {
        if (!TryBuildTakeUrl(out var url))
        {
            return;
        }

        try
        {
            var open = OpenUriAsync ?? ShellDialogs.OpenUriAsync;
            await open(url);
        }
        catch (Exception ex)
        {
            _workspace.NotifyError(ex.Message);
        }
    }

    [RelayCommand]
    private async Task RegenerateCodeAsync()
    {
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

    private bool TryBuildTakeUrl(out string url)
    {
        url = string.Empty;
        if (string.IsNullOrWhiteSpace(_shell.SelectedUrl))
        {
            _workspace.NotifyWarning("Нет адреса для кроссворда");
            return false;
        }

        if (string.IsNullOrWhiteSpace(Code))
        {
            return false;
        }

        url = $"{_shell.SelectedUrl.TrimEnd('/')}/take/{Code}";
        return true;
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

            _shell.MarkSaved();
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
