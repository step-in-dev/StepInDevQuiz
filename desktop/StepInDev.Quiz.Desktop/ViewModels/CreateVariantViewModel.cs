using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class CreateVariantViewModel : ViewModelBase, ILlmGenerationProgress
{
    private readonly MainViewModel _shell;
    private readonly Guid _quizId;
    private CancellationTokenSource? _createCts;
    private bool _closeInProgress;

    public CreateVariantViewModel(MainViewModel shell, Guid quizId, string sourceTitle)
    {
        _shell = shell;
        _quizId = quizId;
        SourceTitle = string.IsNullOrWhiteSpace(sourceTitle) ? "Без названия" : sourceTitle.Trim();
    }

    public Action? CloseRequested { get; set; }

    public Func<Task<string?>>? PickFolderAsync { get; set; }

    public Func<Task>? ShowSettingsAsync { get; set; }

    internal bool AllowClose { get; private set; }

    internal Func<Guid, string?, IProgress<LlmToolActivity>?, CancellationToken, Task>? CreateOverride { get; set; }

    public async Task LoadAsync()
    {
        try
        {
            var preferences = await _shell.Services.For<IGenerationPreferencesStore>().UseAsync(
                store => store.Load(CancellationToken.None));
            MaterialsFolderPath = preferences.Normalized().MaterialsFolderPath;
        }
        catch (Exception ex)
        {
            SetStatus(ExceptionText.Format(ex), isError: true);
        }
    }

    [ObservableProperty]
    public partial string SourceTitle { get; set; }

    [ObservableProperty]
    public partial string MaterialsFolderPath { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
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

    internal void SetTimeProvider(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        Elapsed = new ElapsedClock(timeProvider);
    }

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task CreateAsync()
    {
        IsBusy = true;
        SetStatus("Создание варианта…");
        CurrentActivity = string.Empty;
        CurrentToolCall = string.Empty;
        Elapsed.Start();
        using var cts = new CancellationTokenSource();
        _createCts = cts;
        var toolProgress = new Progress<LlmToolActivity>(activity =>
            GenerationProgressBinder.Apply(
                activity,
                text => CurrentActivity = text,
                text => CurrentToolCall = text));
        try
        {
            var materials = string.IsNullOrWhiteSpace(MaterialsFolderPath) ? null : MaterialsFolderPath.Trim();
            if (CreateOverride is not null)
            {
                await CreateOverride(_quizId, materials, toolProgress, cts.Token);
            }
            else
            {
                await _shell.CreateVariantAndOpenAsync(_quizId, materials, toolProgress, cts.Token);
            }

            await CloseAfterRememberingAsync();
        }
        catch (OperationCanceledException)
        {
            await CloseAfterRememberingAsync();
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
            if (ReferenceEquals(_createCts, cts))
            {
                _createCts = null;
            }

            IsBusy = false;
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
            await RememberFolderAsync();
        }
    }

    [RelayCommand(CanExecute = nameof(CanBrowseMaterialsFolder))]
    private async Task ClearMaterialsFolderAsync()
    {
        MaterialsFolderPath = string.Empty;
        await RememberFolderAsync();
    }

    private async Task<bool> RememberFolderAsync()
    {
        try
        {
            await _shell.Services.For<IGenerationPreferencesStore>().UseAsync(async store =>
            {
                var current = (await store.Load(CancellationToken.None)).Normalized();
                await store.Save(
                    current with { MaterialsFolderPath = MaterialsFolderPath?.Trim() ?? string.Empty },
                    CancellationToken.None);
            });
            return true;
        }
        catch (Exception ex)
        {
            SetStatus(ExceptionText.Format(ex), isError: true);
            return false;
        }
    }

    [RelayCommand]
    private Task Cancel() => RequestCloseAsync();

    public async Task RequestCloseAsync()
    {
        if (AllowClose || _closeInProgress)
        {
            return;
        }

        if (IsBusy)
        {
            SetStatus("Отмена…");
            CurrentActivity = string.Empty;
            CurrentToolCall = string.Empty;
            if (_createCts is not null)
            {
                await _createCts.CancelAsync();
            }

            return;
        }

        await CloseAfterRememberingAsync();
    }

    private async Task CloseAfterRememberingAsync()
    {
        if (AllowClose || _closeInProgress)
        {
            return;
        }

        _closeInProgress = true;
        try
        {
            if (!await RememberFolderAsync())
            {
                return;
            }

            AllowClose = true;
            CloseRequested?.Invoke();
        }
        finally
        {
            if (!AllowClose)
            {
                _closeInProgress = false;
            }
        }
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

    private void SetStatus(string message, bool isError = false)
    {
        Status = message;
        IsStatusError = isError;
    }

    private bool CanCreate() => !IsBusy;

    private bool CanOpenSettings() => !IsBusy;

    private bool CanBrowseMaterialsFolder() => !IsBusy;
}
