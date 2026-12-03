using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop;

namespace StepInDev.Quiz.Desktop.ViewModels;

public abstract partial class LlmGenerationDialogViewModel : ViewModelBase, ILlmGenerationProgress
{
    private CancellationTokenSource? _operationCts;

    protected LlmGenerationDialogViewModel(MainViewModel shell)
    {
        Shell = shell;
    }

    protected MainViewModel Shell { get; }

    public Action? CloseRequested { get; set; }

    public Func<Task<string?>>? PickFolderAsync { get; set; }

    public Func<Task>? ShowSettingsAsync { get; set; }

    internal bool AllowClose { get; private set; }

    [ObservableProperty]
    public partial string MaterialsFolderPath { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BrowseMaterialsFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(ClearMaterialsFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenSettingsCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsStatusError { get; set; }

    [ObservableProperty]
    public partial string CurrentActivity { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CurrentToolCall { get; set; } = string.Empty;

    public ElapsedClock Elapsed { get; private set; } = new();

    protected string? MaterialsFolderOrNull =>
        string.IsNullOrWhiteSpace(MaterialsFolderPath) ? null : MaterialsFolderPath.Trim();

    internal void SetTimeProvider(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        Elapsed = new ElapsedClock(timeProvider);
    }

    protected async Task LoadPreferencesAsync(Action<GenerationPreferences> apply)
    {
        try
        {
            var preferences = await Shell.Services.For<IGenerationPreferencesStore>().UseAsync(
                store => store.Load(CancellationToken.None));
            apply(preferences.Normalized());
        }
        catch (Exception ex)
        {
            SetStatus(ExceptionText.Format(ex), isError: true);
        }
    }

    protected async Task RunOperationAsync(
        string status,
        Func<IProgress<LlmToolActivity>, CancellationToken, Task<bool>> operation)
    {
        IsBusy = true;
        SetStatus(status);
        CurrentActivity = string.Empty;
        CurrentToolCall = string.Empty;
        Elapsed.Start();
        using var cts = new CancellationTokenSource();
        _operationCts = cts;
        var toolProgress = new Progress<LlmToolActivity>(activity =>
            GenerationProgressBinder.Apply(
                activity,
                text => CurrentActivity = text,
                text => CurrentToolCall = text));
        try
        {
            if (await operation(toolProgress, cts.Token))
            {
                CloseDialog();
            }
        }
        catch (OperationCanceledException)
        {
            CloseDialog();
        }
        catch (Exception ex)
        {
            CurrentActivity = string.Empty;
            CurrentToolCall = string.Empty;
            SetStatus(ExceptionText.Format(ex), isError: true);
        }
        finally
        {
            Elapsed.Stop();
            if (ReferenceEquals(_operationCts, cts))
            {
                _operationCts = null;
            }

            IsBusy = false;
        }
    }

    protected async Task<bool> RememberPreferencesAsync(Func<GenerationPreferences, GenerationPreferences> update)
    {
        try
        {
            await Shell.Services.For<IGenerationPreferencesStore>().UseAsync(store =>
                store.Update(update, CancellationToken.None));
            return true;
        }
        catch (Exception ex)
        {
            SetStatus(ExceptionText.Format(ex), isError: true);
            return false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanBrowseMaterialsFolder))]
    private async Task BrowseMaterialsFolderAsync()
    {
        if (PickFolderAsync is null)
        {
            return;
        }

        var path = await PickFolderAsync();
        if (!string.IsNullOrWhiteSpace(path))
        {
            MaterialsFolderPath = path;
        }
    }

    [RelayCommand(CanExecute = nameof(CanBrowseMaterialsFolder))]
    private void ClearMaterialsFolder()
    {
        MaterialsFolderPath = string.Empty;
    }

    [RelayCommand]
    private void Cancel() => RequestClose();

    public void RequestClose()
    {
        if (AllowClose)
        {
            return;
        }

        if (IsBusy)
        {
            CancelInFlight();
            return;
        }

        CloseDialog();
    }

    /// <summary>
    /// Window.Closing: idle chrome close must proceed without a nested Close();
    /// busy close is cancelled so the operation can stop first.
    /// </summary>
    internal bool ShouldCancelWindowClose()
    {
        if (AllowClose)
        {
            return false;
        }

        if (IsBusy)
        {
            CancelInFlight();
            return true;
        }

        AllowClose = true;
        return false;
    }

    protected void CloseDialog()
    {
        if (AllowClose)
        {
            return;
        }

        AllowClose = true;
        CloseRequested?.Invoke();
    }

    [RelayCommand(CanExecute = nameof(CanOpenSettings))]
    private async Task OpenSettingsAsync()
    {
        if (ShowSettingsAsync is null)
        {
            return;
        }

        try
        {
            await ShowSettingsAsync();
        }
        catch (Exception ex)
        {
            SetStatus(ExceptionText.Format(ex), isError: true);
        }
    }

    protected void SetStatus(string message, bool isError = false)
    {
        Status = message;
        IsStatusError = isError;
    }

    partial void OnIsBusyChanged(bool value) => NotifyBusyDependentCommands();

    protected abstract void NotifyBusyDependentCommands();

    private void CancelInFlight()
    {
        SetStatus("Отмена…");
        CurrentActivity = string.Empty;
        CurrentToolCall = string.Empty;
        _operationCts?.Cancel();
    }

    private bool CanBrowseMaterialsFolder() => !IsBusy;

    private bool CanOpenSettings() => !IsBusy;
}
