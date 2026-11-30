using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Desktop.Hosting;
using StepInDev.Quiz.Desktop.Network;
using StepInDev.Quiz.Desktop.Notifications;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Hosting;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly DesktopWebServer? _webServer;
    private readonly DesktopReviewServer? _reviewServer;
    private readonly DebounceGate _portSave = new();
    private readonly DebounceGate _savedFadeGate = new();
    private bool _suppressPortSave;
    private bool _suppressStartWebServerOnLaunchSave;

    public MainViewModel()
        : this(null)
    {
    }

    public MainViewModel(DesktopWebServer? webServer)
        : this(webServer, null)
    {
    }

    public MainViewModel(DesktopWebServer? webServer, DesktopReviewServer? reviewServer)
    {
        _webServer = webServer;
        _reviewServer = reviewServer;
        Port = UiPreferences.DefaultPort;
        StartWebServerOnLaunch = UiPreferences.DefaultStartWebServerOnLaunch;
        IsInitializing = webServer is not null;
        QuizWorkspace = new QuizWorkspaceViewModel(this);
        CrosswordWorkspace = new CrosswordWorkspaceViewModel(this);
        CurrentPage = QuizWorkspace;
        RebuildUrls();
    }

    internal DesktopReviewServer? ReviewServer => _reviewServer;

    public DesktopServices Services { get; } = new();

    public QuizWorkspaceViewModel QuizWorkspace { get; }

    public CrosswordWorkspaceViewModel CrosswordWorkspace { get; }

    public IUserNotifier Notifier { get; set; } = NullUserNotifier.Instance;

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
    [NotifyCanExecuteChangedFor(nameof(ConfigureFirewallCommand))]
    public partial bool IsConfiguringFirewall { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartServerCommand))]
    public partial decimal? Port { get; set; }

    [ObservableProperty]
    public partial bool StartWebServerOnLaunch { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<MarkScaleContent> MarkScales { get; set; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CopyUrlCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenUrlCommand))]
    public partial string? SelectedUrl { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsQuizzesSection))]
    [NotifyPropertyChangedFor(nameof(IsCrosswordsSection))]
    public partial WorkspaceSection SelectedSection { get; set; } = WorkspaceSection.Quizzes;

    [ObservableProperty]
    public partial ViewModelBase? CurrentPage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSaveFailed))]
    [NotifyPropertyChangedFor(nameof(IsSaveStatusHidden))]
    [NotifyPropertyChangedFor(nameof(SaveStatusText))]
    public partial SaveState SaveState { get; set; } = SaveState.Idle;

    [ObservableProperty]
    public partial string SaveError { get; set; } = string.Empty;

    public bool IsQuizzesSection => SelectedSection == WorkspaceSection.Quizzes;

    public bool IsCrosswordsSection => SelectedSection == WorkspaceSection.Crosswords;

    public ObservableCollection<string> Urls { get; } = [];

    public bool IsPortEnabled => !IsServerRunning && !IsBusy && !IsInitializing;

    public bool ShowInitializationError =>
        !IsInitializing && !string.IsNullOrWhiteSpace(InitializationError);

    public bool IsSaveFailed => SaveState == SaveState.Failed;

    public bool IsSaveStatusHidden => SaveState == SaveState.Idle;

    public string SaveStatusText => SaveState switch
    {
        SaveState.Saving => "Сохранение…",
        SaveState.Saved => "Сохранено",
        SaveState.Failed => "Не сохранено",
        _ => string.Empty
    };

    public void BeginSaving() => SaveState = SaveState.Saving;

    public void MarkSaved()
    {
        SaveState = SaveState.Saved;
        SaveError = string.Empty;
        _ = FadeSavedStatusAsync();
    }

    public void MarkSaveFailed(Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);
        SaveState = SaveState.Failed;
        SaveError = ex.Message;
    }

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
            Services.Attach(services);
            await LoadUiPreferencesAsync().ConfigureAwait(true);
            await ReloadMarkScalesAsync().ConfigureAwait(true);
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

    public async Task ShowWorkspaceAsync()
    {
        await SelectSectionAsync(WorkspaceSection.Quizzes);
        await QuizWorkspace.LoadAsync();
    }

    public async Task SelectQuizInWorkspaceAsync(Guid quizId)
    {
        await SelectSectionAsync(WorkspaceSection.Quizzes);
        await QuizWorkspace.SelectQuizAsync(quizId);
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

    private static Window? GetOwnerWindow() => ShellDialogs.GetOwnerWindow();

    [RelayCommand]
    private Task ShowQuizzesSectionAsync() => SelectSectionAsync(WorkspaceSection.Quizzes);

    [RelayCommand]
    private Task ShowCrosswordsSectionAsync() => SelectSectionAsync(WorkspaceSection.Crosswords);

    public async Task SelectSectionAsync(WorkspaceSection section)
    {
        if (SelectedSection == section && ReferenceEquals(CurrentPage, PageFor(section)))
        {
            return;
        }

        try
        {
            await FlushSectionAsync(SelectedSection);
        }
        catch (Exception ex)
        {
            NotifyLeavingSectionError(ex);
            return;
        }

        SelectedSection = section;
        CurrentPage = PageFor(section);
        if (section == WorkspaceSection.Crosswords)
        {
            await CrosswordWorkspace.LoadAsync();
        }
        else
        {
            await QuizWorkspace.LoadAsync();
        }
    }

    public async Task FlushOpenWorkspacesAsync()
    {
        try
        {
            await QuizWorkspace.EnsureCurrentSavedAsync();
        }
        catch (Exception ex)
        {
            QuizWorkspace.NotifyCaughtError(ex);
        }

        try
        {
            await CrosswordWorkspace.EnsureCurrentSavedAsync();
        }
        catch (Exception ex)
        {
            CrosswordWorkspace.NotifyCaughtError(ex);
        }
    }

    private void NotifyLeavingSectionError(Exception ex)
    {
        if (SelectedSection == WorkspaceSection.Crosswords)
        {
            CrosswordWorkspace.NotifyCaughtError(ex);
            return;
        }

        QuizWorkspace.NotifyCaughtError(ex);
    }

    private ViewModelBase PageFor(WorkspaceSection section) =>
        section == WorkspaceSection.Crosswords ? CrosswordWorkspace : QuizWorkspace;

    private Task FlushSectionAsync(WorkspaceSection section) =>
        section == WorkspaceSection.Crosswords
            ? CrosswordWorkspace.EnsureCurrentSavedAsync()
            : QuizWorkspace.EnsureCurrentSavedAsync();

    public async Task<Guid?> ShowCrosswordGeneratorAsync(
        Guid? folderId,
        CrosswordDetails? existing = null)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var viewModel = new CrosswordViewModel(this, folderId, existing);
        var window = new CrosswordWindow
        {
            DataContext = viewModel
        };
        viewModel.CloseRequested = window.Close;
        viewModel.ConfirmAsync = (title, message) => ShellDialogs.ConfirmAsync(window, title, message);
        viewModel.ShowGenerateWordsDialogAsync = hasExistingText =>
            ShowGenerateCrosswordDialogAsync(
                window,
                CrosswordGenerationMode.WordsAndClues,
                hasExistingText,
                [],
                []);
        viewModel.ShowGenerateCluesDialogAsync = (words, filled) =>
            ShowGenerateCrosswordDialogAsync(
                window,
                CrosswordGenerationMode.CluesOnly,
                hasExistingText: false,
                words,
                filled);
        await window.ShowDialog(owner);
        return viewModel.SavedId;
    }

    public async Task<GeneratedCrosswordWords?> ShowGenerateCrosswordDialogAsync(
        Window owner,
        CrosswordGenerationMode mode,
        bool hasExistingText,
        IReadOnlyList<string> wordsNeedingClue,
        IReadOnlyList<CrosswordEntry> filledEntries)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var viewModel = new GenerateCrosswordViewModel(
            this,
            mode,
            hasExistingText,
            wordsNeedingClue,
            filledEntries);
        var window = new GenerateCrosswordWindow
        {
            DataContext = viewModel
        };
        viewModel.CloseRequested = window.Close;
        viewModel.PickFolderAsync = () => ShellDialogs.PickFolderAsync(owner);
        viewModel.ShowSettingsAsync = () => ShowLlmSettingsAsync(window);
        window.Closing += (_, e) =>
        {
            if (viewModel.AllowClose)
            {
                return;
            }

            e.Cancel = true;
            RequestGenerateCrosswordClose(viewModel);
        };
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
        return viewModel.Result;
    }

    private static void RequestGenerateCrosswordClose(GenerateCrosswordViewModel viewModel)
    {
        viewModel.RequestCloseAsync().ContinueWith(
            static task =>
            {
                if (task.Exception is not null)
                {
                    Trace.WriteLine(task.Exception);
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }

    public async Task<GeneratedCrosswordWords> GenerateCrosswordWordsAsync(
        CrosswordWordsGenerationRequest request,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var scope = Services.CreateScope();
        var settingsStore = scope.ServiceProvider.GetRequiredService<ILlmSettingsStore>();
        var generation = scope.ServiceProvider.GetRequiredService<ICrosswordLlmService>();
        var settings = await settingsStore.Load(cancellationToken);
        return await generation.GenerateWords(request, settings, toolProgress, cancellationToken);
    }

    public async Task<IReadOnlyList<CrosswordEntry>> GenerateCrosswordCluesAsync(
        CrosswordCluesGenerationRequest request,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var scope = Services.CreateScope();
        var settingsStore = scope.ServiceProvider.GetRequiredService<ILlmSettingsStore>();
        var generation = scope.ServiceProvider.GetRequiredService<ICrosswordLlmService>();
        var settings = await settingsStore.Load(cancellationToken);
        return await generation.GenerateClues(request, settings, toolProgress, cancellationToken);
    }

    [RelayCommand]
    private async Task ShowNewQuizSettingsAsync()
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return;
        }

        await ShowNewQuizSettingsAsync(owner);
    }

    public async Task ShowNewQuizSettingsAsync(Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var viewModel = new NewQuizSettingsViewModel(this);
        var window = new NewQuizSettingsWindow
        {
            DataContext = viewModel
        };
        viewModel.CloseRequested = window.Close;
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
    }

    [RelayCommand]
    private async Task ShowMarkScaleSettingsAsync()
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return;
        }

        await ShowMarkScaleSettingsAsync(owner);
    }

    public async Task ShowMarkScaleSettingsAsync(Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var viewModel = new MarkScaleSettingsViewModel(this);
        var window = new MarkScaleSettingsWindow
        {
            DataContext = viewModel
        };
        viewModel.CloseRequested = window.Close;
        viewModel.ConfirmAsync = (title, message) => ShellDialogs.ConfirmAsync(window, title, message);
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
    }

    public async Task ReloadMarkScalesAsync()
    {
        var scales = await Services.For<IMarkScaleService>().UseAsync(service => service.List());
        MarkScales = scales;
        QuizWorkspace.SelectedEditor?.SyncMarkScaleAfterLibraryReload(scales);
        QuizWorkspace.AttemptsPanel.NotifyMarkScaleChanged();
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
        viewModel.PickFolderAsync = () => ShellDialogs.PickFolderAsync(owner);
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

    public async Task GenerateQuizAndOpenAsync(
        QuizGenerationRequest request,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await QuizWorkspace.EnsureCurrentSavedAsync();
        var folderId = QuizWorkspace.GetTargetFolderId();

        cancellationToken.ThrowIfCancellationRequested();

        using var scope = Services.CreateScope();
        var settingsStore = scope.ServiceProvider.GetRequiredService<ILlmSettingsStore>();
        var generation = scope.ServiceProvider.GetRequiredService<IQuizGenerationService>();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();

        var settings = await settingsStore.Load(cancellationToken);
        var generated = await generation.Generate(request, settings, toolProgress, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var id = await quizService.Create(folderId, cancellationToken);
        var existing = await quizService.GetById(id, cancellationToken);
        await quizService.Save(existing with
        {
            Title = generated.Title,
            Questions = generated.Questions
        }, cancellationToken);

        QuizWorkspace.ShowQuestionsTab();

        await SelectQuizInWorkspaceAsync(id);
    }

    public async Task ShowCreateVariantAsync(Guid quizId, string sourceTitle)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return;
        }

        var viewModel = new CreateVariantViewModel(this, quizId, sourceTitle);
        var window = new CreateVariantWindow
        {
            DataContext = viewModel
        };
        viewModel.CloseRequested = window.Close;
        viewModel.PickFolderAsync = () => ShellDialogs.PickFolderAsync(owner);
        viewModel.ShowSettingsAsync = () => ShowLlmSettingsAsync(window);
        window.Closing += (_, e) =>
        {
            if (viewModel.AllowClose)
            {
                return;
            }

            e.Cancel = true;
            RequestCreateVariantClose(viewModel);
        };
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
    }

    private static void RequestCreateVariantClose(CreateVariantViewModel viewModel)
    {
        viewModel.RequestCloseAsync().ContinueWith(
            static task =>
            {
                if (task.Exception is not null)
                {
                    Trace.WriteLine(task.Exception);
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }

    public async Task CreateVariantAndOpenAsync(
        Guid quizId,
        string? materialsFolderPath = null,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var scope = Services.CreateScope();
        var settingsStore = scope.ServiceProvider.GetRequiredService<ILlmSettingsStore>();
        var variantService = scope.ServiceProvider.GetRequiredService<IQuizVariantService>();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();

        var source = await quizService.GetById(quizId, cancellationToken);
        var library = await quizService.ListLibrary(cancellationToken);
        var folderId = ResolveFolderId(source, library);

        var settings = await settingsStore.Load(cancellationToken);
        var result = await variantService.CreateVariant(
            new QuizVariantRequest(source, materialsFolderPath),
            settings,
            toolProgress,
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        // Allocate the title immediately before create/save so a quiz added during the LLM wait
        // is reflected in the next free «вариант N».
        library = await quizService.ListLibrary(cancellationToken);
        var titlesInFolder = library
            .Where(entry => entry.FolderId == folderId)
            .Select(entry => entry.Title)
            .ToList();
        var title = QuizVariantTitle.Next(source.Title, titlesInFolder);

        var id = await quizService.Create(folderId, cancellationToken);
        var existing = await quizService.GetById(id, cancellationToken);
        await quizService.Save(existing with
        {
            Title = title,
            Questions = result.Quiz.Questions,
            Mode = source.Mode,
            TimeLimitMinutes = source.TimeLimitMinutes,
            MarkScaleId = source.MarkScaleId,
            QuestionShuffle = source.QuestionShuffle
        }, cancellationToken);

        QuizWorkspace.ShowQuestionsTab();

        await SelectQuizInWorkspaceAsync(id);

        var message = result.CopiedImageQuestions > 0
            ? $"Создан вариант «{title}». Вопросов с изображением без изменений: {result.CopiedImageQuestions}."
            : $"Создан вариант «{title}».";
        Notifier.Show(message, NotificationType.Success);
    }

    private static Guid? ResolveFolderId(QuizContent source, IReadOnlyList<QuizLibraryEntry> library)
    {
        foreach (var entry in library)
        {
            if (entry.Id == source.Id)
            {
                return entry.FolderId;
            }
        }

        return null;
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

            await ShellDialogs.ShowMessageAsync("Брандмауэр Windows", message);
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
        }
        catch (OperationCanceledException)
        {
            IsServerRunning = false;
        }
        catch (Exception ex)
        {
            IsServerRunning = false;
            NotifyCaughtError(ex);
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
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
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

        await ShellDialogs.CopyTextToClipboardAsync(SelectedUrl);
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
            await ShellDialogs.OpenUriAsync(SelectedUrl);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    partial void OnPortChanged(decimal? value)
    {
        // NumericUpDown clears to null while editing; Assist restores on LostFocus.
        if (value is null)
        {
            return;
        }

        RebuildUrls();
        if (_suppressPortSave || !Services.IsReady)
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

    partial void OnStartWebServerOnLaunchChanged(bool value)
    {
        if (_suppressStartWebServerOnLaunchSave || !Services.IsReady)
        {
            return;
        }

        _ = PersistStartWebServerOnLaunchAsync(value);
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
        var preferences = await Services.For<IUiPreferencesStore>().UseAsync(store => store.Load());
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

    private async Task PersistStartWebServerOnLaunchAsync(bool startWebServerOnLaunch)
    {
        try
        {
            await Services.For<IUiPreferencesStore>().UseAsync(store =>
                store.Update(current => current with { StartWebServerOnLaunch = startWebServerOnLaunch }));
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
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
            NotifyCaughtError(ex);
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
            NotifyCaughtError(ex);
        }
    }

    private void NotifyCaughtError(Exception ex) =>
        Notifier.Show(ExceptionText.Format(ex), NotificationType.Error);

    private async Task FadeSavedStatusAsync()
    {
        try
        {
            await _savedFadeGate.RunAsync(async cancellationToken =>
            {
                await Task.Delay(2500, cancellationToken);
                if (SaveState == SaveState.Saved)
                {
                    SaveState = SaveState.Idle;
                }
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private Task<UiPreferences> PersistPortCoreAsync(int port, CancellationToken cancellationToken) =>
        Services.For<IUiPreferencesStore>().UseAsync(store =>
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
    /// attach a DI container so quiz/folder/UI preference helpers work without BootstrapAsync.
    /// </summary>
    internal void AttachServicesForTests(IServiceProvider services) => Services.Attach(services);
}
