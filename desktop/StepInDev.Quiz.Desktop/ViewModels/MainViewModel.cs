using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Hosting;
using StepInDev.Quiz.Desktop.Network;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Hosting;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private IServiceProvider? _services;
    private readonly DesktopWebServer? _webServer;
    private readonly DebounceGate _portSave = new();
    private readonly DebounceGate _timeLimitSave = new();
    private bool _suppressPortSave;
    private bool _suppressStartWebServerOnLaunchSave;
    private bool _suppressCollectStudentInfoSave;
    private bool _suppressTimeLimitSave;

    public MainViewModel()
        : this(null)
    {
    }

    public MainViewModel(DesktopWebServer? webServer)
    {
        _webServer = webServer;
        Port = UiPreferences.DefaultPort;
        StartWebServerOnLaunch = UiPreferences.DefaultStartWebServerOnLaunch;
        IsInitializing = webServer is not null;
        RebuildUrls();
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartServerCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopServerCommand))]
    [NotifyCanExecuteChangedFor(nameof(CopyUrlCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenUrlCommand))]
    [NotifyPropertyChangedFor(nameof(WindowTitle))]
    public partial bool IsServerRunning { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartServerCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopServerCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartServerCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopServerCommand))]
    [NotifyPropertyChangedFor(nameof(IsPortEnabled))]
    [NotifyPropertyChangedFor(nameof(ShowInitializationError))]
    public partial bool IsInitializing { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowInitializationError))]
    public partial string? InitializationError { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHostError))]
    public partial string? HostError { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfigureFirewallCommand))]
    public partial bool IsConfiguringFirewall { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartServerCommand))]
    public partial decimal? Port { get; set; }

    [ObservableProperty]
    public partial bool StartWebServerOnLaunch { get; set; }

    [ObservableProperty]
    public partial bool CollectStudentInfo { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTimeLimitMinutesEnabled))]
    public partial bool LimitTime { get; set; }

    [ObservableProperty]
    public partial decimal? TimeLimitMinutes { get; set; } = QuizLimits.DefaultTimeLimitMinutes;

    public bool IsTimeLimitMinutesEnabled => LimitTime;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CopyUrlCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenUrlCommand))]
    public partial string? SelectedUrl { get; set; }

    [ObservableProperty]
    public partial ViewModelBase? CurrentPage { get; set; }

    public ObservableCollection<string> Urls { get; } = [];

    public bool IsPortEnabled => !IsServerRunning && !IsBusy && !IsInitializing;

    public bool ShowInitializationError =>
        !IsInitializing && !string.IsNullOrWhiteSpace(InitializationError);

    public bool HasHostError => !string.IsNullOrWhiteSpace(HostError);

    public bool IsWindowsFirewallAvailable { get; } = OperatingSystem.IsWindows();

    private static readonly string AppVersion =
        typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    public string WindowTitle => IsServerRunning
        ? $"StepInDev Quiz {AppVersion} — Веб-сервер запущен"
        : $"StepInDev Quiz {AppVersion} — Веб-сервер остановлен";

    public async Task BootstrapAsync(Action<ServiceProvider> onServicesBuilt)
    {
        ArgumentNullException.ThrowIfNull(onServicesBuilt);

        IsInitializing = true;
        InitializationError = null;
        try
        {
            var services = await Task.Run(DesktopComposition.BuildServiceProvider).ConfigureAwait(true);
            onServicesBuilt(services);
            _services = services;
            await LoadUiPreferencesAsync().ConfigureAwait(true);
            await LoadTakingPreferencesAsync().ConfigureAwait(true);
            await ShowWorkspaceAsync().ConfigureAwait(true);
            if (StartWebServerOnLaunch)
            {
                await StartServerAsync().ConfigureAwait(true);
            }
        }
        catch (Exception ex)
        {
            InitializationError = ex.Message;
            Debug.WriteLine(ex);
        }
        finally
        {
            IsInitializing = false;
        }
    }

    public static async Task OpenUriAsync(string url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            throw new InvalidOperationException("Некорректный адрес.");
        }

        var owner = GetOwnerWindow();
        var launcher = TopLevel.GetTopLevel(owner)?.Launcher
            ?? throw new InvalidOperationException("Не удалось открыть браузер.");
        await launcher.LaunchUriAsync(uri);
    }

    public async Task ShowWorkspaceAsync()
    {
        if (CurrentPage is QuizWorkspaceViewModel existing)
        {
            await existing.LoadAsync();
            return;
        }

        var workspace = new QuizWorkspaceViewModel(this);
        CurrentPage = workspace;
        await workspace.LoadAsync();
    }

    public async Task SelectQuizInWorkspaceAsync(Guid quizId)
    {
        if (CurrentPage is not QuizWorkspaceViewModel workspace)
        {
            workspace = new QuizWorkspaceViewModel(this);
            CurrentPage = workspace;
            await workspace.LoadAsync();
        }

        await workspace.SelectQuizAsync(quizId);
    }

    public async Task ShowLlmSettingsAsync(Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var viewModel = new LlmSettingsViewModel(this);
        var window = new LlmSettingsWindow
        {
            DataContext = viewModel
        };
        viewModel.CloseRequested = window.Close;
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
    }

    public async Task ShowGenerateQuizAsync()
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return;
        }

        var viewModel = new GenerateQuizViewModel(this);
        var window = new GenerateQuizWindow
        {
            DataContext = viewModel
        };
        viewModel.CloseRequested = window.Close;
        viewModel.PickFolderAsync = () => PickMaterialsFolderAsync(owner);
        viewModel.ShowSettingsAsync = () => ShowLlmSettingsAsync(window);
        window.Closing += (_, e) =>
        {
            if (viewModel.AllowClose)
            {
                return;
            }

            e.Cancel = true;
            RequestGenerateQuizClose(viewModel);
        };
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
    }

    private static void RequestGenerateQuizClose(GenerateQuizViewModel viewModel)
    {
        // Closing must cancel synchronously; finish remember-then-close without an async void handler.
        viewModel.RequestCloseAsync().ContinueWith(
            static task =>
            {
                if (task.Exception is not null)
                {
                    System.Diagnostics.Trace.WriteLine(task.Exception);
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }

    public static async Task<QuizPackageImportSelection?> ShowImportPackageAsync(QuizPackageDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var viewModel = new ImportPackageViewModel(document);
        var window = new ImportPackageWindow
        {
            DataContext = viewModel
        };
        QuizPackageImportSelection? selection = null;
        viewModel.CloseRequested = result =>
        {
            selection = result;
            window.Close();
        };
        await window.ShowDialog(owner);
        return selection;
    }

    public async Task GenerateQuizAndOpenAsync(
        QuizGenerationRequest request,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        Guid? folderId = null;
        if (CurrentPage is QuizWorkspaceViewModel workspace)
        {
            await workspace.EnsureCurrentSavedAsync();
            folderId = workspace.GetTargetFolderId();
        }

        cancellationToken.ThrowIfCancellationRequested();

        using var scope = CreateScope();
        var settingsStore = scope.ServiceProvider.GetRequiredService<ILlmSettingsStore>();
        var generation = scope.ServiceProvider.GetRequiredService<IQuizGenerationService>();
        var drafts = scope.ServiceProvider.GetRequiredService<IQuizDraftService>();

        var settings = await settingsStore.Load(cancellationToken);
        var generated = await generation.Generate(request, settings, toolProgress, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var id = await drafts.Create(folderId, cancellationToken);
        var existing = await drafts.GetById(id, cancellationToken);
        await drafts.Save(existing with
        {
            Title = generated.Title,
            Questions = generated.Questions
        }, cancellationToken);

        if (CurrentPage is QuizWorkspaceViewModel openWorkspace)
        {
            openWorkspace.ShowQuestionsTab();
        }

        await SelectQuizInWorkspaceAsync(id);
    }

    public async Task<T> UseDraftServiceAsync<T>(Func<IQuizDraftService, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IQuizDraftService>();
        return await action(service);
    }

    public Task UseDraftServiceAsync(Func<IQuizDraftService, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return UseDraftServiceAsync(async service =>
        {
            await action(service);
            return 0;
        });
    }

    public async Task<T> UseFolderServiceAsync<T>(Func<IQuizFolderService, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IQuizFolderService>();
        return await action(service);
    }

    public Task UseFolderServiceAsync(Func<IQuizFolderService, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return UseFolderServiceAsync(async service =>
        {
            await action(service);
            return 0;
        });
    }

    public async Task<T> UsePackageServiceAsync<T>(Func<IQuizPackageService, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IQuizPackageService>();
        return await action(service);
    }

    public async Task<T> UseDocxExportServiceAsync<T>(Func<IQuizDocxExportService, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IQuizDocxExportService>();
        return await action(service);
    }

    public static async Task<string?> PickSavePackagePathAsync(string suggestedFileName)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Экспорт тестов",
            SuggestedFileName = suggestedFileName,
            DefaultExtension = "sidquiz",
            FileTypeChoices =
            [
                new FilePickerFileType("Пакет StepInDev Quiz")
                {
                    Patterns = ["*.sidquiz"]
                }
            ]
        });

        return file?.TryGetLocalPath();
    }

    public static async Task<string?> PickSaveDocxPathAsync(string suggestedFileName)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Экспорт в Word",
            SuggestedFileName = suggestedFileName,
            DefaultExtension = "docx",
            FileTypeChoices =
            [
                new FilePickerFileType("Документ Word")
                {
                    Patterns = ["*.docx"]
                }
            ]
        });

        return file?.TryGetLocalPath();
    }

    public static async Task<string?> PickOpenPackagePathAsync()
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Импорт тестов",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Пакет StepInDev Quiz")
                {
                    Patterns = ["*.sidquiz"]
                }
            ]
        });

        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task<T> UseLlmSettingsStoreAsync<T>(Func<ILlmSettingsStore, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<ILlmSettingsStore>();
        return await action(store);
    }

    public Task UseLlmSettingsStoreAsync(Func<ILlmSettingsStore, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return UseLlmSettingsStoreAsync(async store =>
        {
            await action(store);
            return 0;
        });
    }

    public async Task<T> UseGenerationPreferencesStoreAsync<T>(Func<IGenerationPreferencesStore, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IGenerationPreferencesStore>();
        return await action(store);
    }

    public Task UseGenerationPreferencesStoreAsync(Func<IGenerationPreferencesStore, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return UseGenerationPreferencesStoreAsync(async store =>
        {
            await action(store);
            return 0;
        });
    }

    public async Task<T> UseUiPreferencesStoreAsync<T>(Func<IUiPreferencesStore, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IUiPreferencesStore>();
        return await action(store);
    }

    public Task UseUiPreferencesStoreAsync(Func<IUiPreferencesStore, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return UseUiPreferencesStoreAsync(async store =>
        {
            await action(store);
            return 0;
        });
    }

    public async Task<T> UseTakingPreferencesStoreAsync<T>(Func<ITakingPreferencesStore, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<ITakingPreferencesStore>();
        return await action(store);
    }

    public Task UseTakingPreferencesStoreAsync(Func<ITakingPreferencesStore, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return UseTakingPreferencesStoreAsync(async store =>
        {
            await action(store);
            return 0;
        });
    }

    public async Task<T> UseAttemptServiceAsync<T>(Func<IQuizAttemptService, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IQuizAttemptService>();
        return await action(service);
    }

    public Task UseAttemptServiceAsync(Func<IQuizAttemptService, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return UseAttemptServiceAsync(async service =>
        {
            await action(service);
            return 0;
        });
    }

    public static async Task<string?> PromptTextAsync(string title, string message, string initialText, string placeholder)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var window = new TextPromptWindow
        {
            Title = title,
            Message = message,
            Text = initialText,
            Placeholder = placeholder
        };
        return await window.ShowDialog<string?>(owner);
    }

    public static async Task<bool> ConfirmAsync(string title, string message)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return false;
        }

        var window = new ConfirmWindow
        {
            Title = title,
            Message = message
        };
        return await window.ShowDialog<bool>(owner);
    }

    public static async Task ShowMessageAsync(string title, string message)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return;
        }

        var window = new MessageWindow
        {
            Title = title,
            Message = message
        };
        await window.ShowDialog(owner);
    }

    [RelayCommand(CanExecute = nameof(CanConfigureFirewall))]
    private async Task ConfigureFirewallAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        await ConfigureWindowsFirewallAsync();
    }

    [SupportedOSPlatform("windows")]
    private async Task ConfigureWindowsFirewallAsync()
    {
        IsConfiguringFirewall = true;
        try
        {
            var exePath = Environment.ProcessPath ?? string.Empty;
            var elevatedRunner = new WindowsElevatedProcessRunner();
            var result = await Task.Run(() => WindowsFirewall.Configure(exePath, elevatedRunner));

            var message = result switch
            {
                FirewallConfigResult.Success =>
                    "Теперь StepInDev Quiz сможет принимать подключения с других устройств в локальной сети, в том числе в сетях, которые Windows считает общедоступными.",
                FirewallConfigResult.Cancelled =>
                    "Чтобы изменить брандмауэр, нужны права администратора.",
                FirewallConfigResult.ExeNotFound =>
                    $"Исполняемый файл не найден:\n{exePath}",
                _ => "Не удалось обновить правила брандмауэра."
            };

            await ShowMessageAsync("Брандмауэр Windows", message);
        }
        finally
        {
            IsConfiguringFirewall = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanStartServer))]
    private async Task StartServerAsync()
    {
        if (_webServer is null)
        {
            return;
        }

        var port = NormalizePort(Port);
        IsBusy = true;
        OnPropertyChanged(nameof(IsPortEnabled));
        try
        {
            await PersistPortNowAsync(port);
            await _webServer.StartAsync(port);
            Port = port;
            RebuildUrls();
            IsServerRunning = true;
            HostError = null;
        }
        catch (OperationCanceledException)
        {
            IsServerRunning = false;
            HostError = null;
        }
        catch (Exception ex)
        {
            IsServerRunning = false;
            HostError = ex.Message;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsPortEnabled));
        }
    }

    [RelayCommand(CanExecute = nameof(CanStopServer))]
    private async Task StopServerAsync()
    {
        if (_webServer is null)
        {
            return;
        }

        IsBusy = true;
        OnPropertyChanged(nameof(IsPortEnabled));
        try
        {
            await _webServer.StopAsync();
            IsServerRunning = false;
            HostError = null;
        }
        catch (Exception ex)
        {
            HostError = ex.Message;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsPortEnabled));
        }
    }

    [RelayCommand(CanExecute = nameof(CanUseSelectedUrl))]
    private async Task CopyUrlAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedUrl))
        {
            return;
        }

        var owner = GetOwnerWindow();
        var clipboard = TopLevel.GetTopLevel(owner)?.Clipboard;
        if (clipboard is null)
        {
            return;
        }

        await clipboard.SetTextAsync(SelectedUrl);
    }

    [RelayCommand(CanExecute = nameof(CanUseSelectedUrl))]
    private async Task OpenUrlAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedUrl))
        {
            return;
        }

        try
        {
            await OpenUriAsync(SelectedUrl);
        }
        catch (Exception ex)
        {
            HostError = ex.Message;
        }
    }

    partial void OnPortChanged(decimal? value)
    {
        RebuildUrls();
        if (_suppressPortSave || _services is null)
        {
            return;
        }

        _ = PersistPortDebouncedAsync(NormalizePort(value));
    }

    [RelayCommand]
    private void ToggleStartWebServerOnLaunch()
    {
        StartWebServerOnLaunch = !StartWebServerOnLaunch;
    }

    [RelayCommand]
    private void ToggleCollectStudentInfo()
    {
        CollectStudentInfo = !CollectStudentInfo;
    }

    [RelayCommand]
    private void ToggleLimitTime()
    {
        LimitTime = !LimitTime;
    }

    partial void OnStartWebServerOnLaunchChanged(bool value)
    {
        if (_suppressStartWebServerOnLaunchSave || _services is null)
        {
            return;
        }

        _ = PersistStartWebServerOnLaunchAsync(value);
    }

    partial void OnCollectStudentInfoChanged(bool value)
    {
        if (_suppressCollectStudentInfoSave || _services is null)
        {
            return;
        }

        _ = PersistCollectStudentInfoAsync(value);
    }

    partial void OnLimitTimeChanged(bool value)
    {
        if (_suppressTimeLimitSave || _services is null)
        {
            return;
        }

        if (value && TimeLimitMinutes is null)
        {
            _suppressTimeLimitSave = true;
            try
            {
                TimeLimitMinutes = QuizLimits.DefaultTimeLimitMinutes;
            }
            finally
            {
                _suppressTimeLimitSave = false;
            }
        }

        _ = PersistTimeLimitDebouncedAsync();
    }

    partial void OnTimeLimitMinutesChanged(decimal? value)
    {
        if (_suppressTimeLimitSave || _services is null)
        {
            return;
        }

        _ = PersistTimeLimitDebouncedAsync();
    }

    partial void OnIsServerRunningChanged(bool value) => OnPropertyChanged(nameof(IsPortEnabled));

    private bool CanStartServer() =>
        _webServer is not null && !IsServerRunning && !IsBusy && !IsInitializing && Port is not null;

    private bool CanStopServer() =>
        _webServer is not null && IsServerRunning && !IsBusy && !IsInitializing;

    private bool CanUseSelectedUrl() =>
        IsServerRunning && !string.IsNullOrWhiteSpace(SelectedUrl);

    private bool CanConfigureFirewall() =>
        IsWindowsFirewallAvailable && !IsConfiguringFirewall;

    private async Task LoadUiPreferencesAsync()
    {
        var preferences = await UseUiPreferencesStoreAsync(store => store.Load());
        var normalized = preferences.Normalized();
        _suppressPortSave = true;
        _suppressStartWebServerOnLaunchSave = true;
        try
        {
            Port = normalized.Port;
            StartWebServerOnLaunch = normalized.StartWebServerOnLaunch;
        }
        finally
        {
            _suppressPortSave = false;
            _suppressStartWebServerOnLaunchSave = false;
        }

        RebuildUrls();
    }

    private async Task LoadTakingPreferencesAsync()
    {
        var preferences = await UseTakingPreferencesStoreAsync(store => store.Load());
        var normalized = preferences.Normalized();
        _suppressCollectStudentInfoSave = true;
        _suppressTimeLimitSave = true;
        try
        {
            CollectStudentInfo = normalized.CollectStudentInfo;
            LimitTime = normalized.TimeLimitMinutes is not null;
            TimeLimitMinutes = normalized.TimeLimitMinutes ?? QuizLimits.DefaultTimeLimitMinutes;
        }
        finally
        {
            _suppressCollectStudentInfoSave = false;
            _suppressTimeLimitSave = false;
        }
    }

    private async Task PersistStartWebServerOnLaunchAsync(bool startWebServerOnLaunch)
    {
        try
        {
            await UseUiPreferencesStoreAsync(store =>
                store.Update(current => current with { StartWebServerOnLaunch = startWebServerOnLaunch }));
        }
        catch (Exception ex)
        {
            HostError = ex.Message;
        }
    }

    private async Task PersistCollectStudentInfoAsync(bool collectStudentInfo)
    {
        try
        {
            await UseTakingPreferencesStoreAsync(store =>
                store.Update(current => current with { CollectStudentInfo = collectStudentInfo }));
            if (CurrentPage is QuizWorkspaceViewModel workspace)
            {
                workspace.AttemptsPanel.RefreshNow();
            }
        }
        catch (Exception ex)
        {
            HostError = ex.Message;
        }
    }

    private async Task PersistTimeLimitDebouncedAsync()
    {
        try
        {
            await _timeLimitSave.RunAsync(async cancellationToken =>
            {
                await Task.Delay(300, cancellationToken);
                await PersistTimeLimitCoreAsync(cancellationToken);
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            HostError = ex.Message;
        }
    }

    private Task<TakingPreferences> PersistTimeLimitCoreAsync(CancellationToken cancellationToken)
    {
        int? minutes = LimitTime ? NormalizeTimeLimitMinutes(TimeLimitMinutes) : null;
        return UseTakingPreferencesStoreAsync(store =>
            store.Update(current => current with { TimeLimitMinutes = minutes }, cancellationToken));
    }

    private static int NormalizeTimeLimitMinutes(decimal? minutes)
    {
        if (minutes is null)
        {
            return QuizLimits.DefaultTimeLimitMinutes;
        }

        var value = (int)minutes.Value;
        if (value is < QuizLimits.MinTimeLimitMinutes or > QuizLimits.MaxTimeLimitMinutes)
        {
            return QuizLimits.DefaultTimeLimitMinutes;
        }

        return value;
    }

    private async Task PersistPortDebouncedAsync(int port)
    {
        try
        {
            await _portSave.RunAsync(async cancellationToken =>
            {
                await Task.Delay(300, cancellationToken);
                await PersistPortCoreAsync(port, cancellationToken);
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            HostError = ex.Message;
        }
    }

    private async Task PersistPortNowAsync(int port)
    {
        try
        {
            await _portSave.RunAsync(cancellationToken => PersistPortCoreAsync(port, cancellationToken));
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            HostError = ex.Message;
        }
    }

    private Task<UiPreferences> PersistPortCoreAsync(int port, CancellationToken cancellationToken) =>
        UseUiPreferencesStoreAsync(store =>
            store.Update(current => current with { Port = port }, cancellationToken));

    private void RebuildUrls()
    {
        var port = NormalizePort(Port);
        var previous = SelectedUrl;
        var urls = HostListenUrls.Build(
            AvailableIps.GetIps(),
            MdnsHostName.TryGetLocalUrlHost(out var mdns) ? mdns : null,
            port);

        Urls.Clear();
        foreach (var url in urls)
        {
            Urls.Add(url);
        }

        if (previous is not null && urls.Contains(previous, StringComparer.Ordinal))
        {
            SelectedUrl = previous;
        }
        else
        {
            SelectedUrl = urls.Count > 0 ? urls[0] : null;
        }
    }

    private static int NormalizePort(decimal? port)
    {
        if (port is null)
        {
            return UiPreferences.DefaultPort;
        }

        var value = (int)port.Value;
        return new UiPreferences(UiPreferences.DefaultTreePaneWidth, value).Normalized().Port;
    }

    /// <summary>
    /// Test seam (pair with <see cref="QuizWorkspaceViewModel.AttachEditorForTests"/>):
    /// attach a DI container so draft/folder/UI preference helpers work without BootstrapAsync.
    /// </summary>
    internal void AttachServicesForTests(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
    }

    private IServiceScope CreateScope()
    {
        if (_services is null)
        {
            throw new InvalidOperationException("Приложение не инициализировано.");
        }

        return _services.CreateScope();
    }

    private static async Task<string?> PickMaterialsFolderAsync(Window owner)
    {
        var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Папка с материалами",
            AllowMultiple = false
        });

        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    private static Window? GetOwnerWindow()
    {
        return Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;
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
