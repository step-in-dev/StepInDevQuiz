using System.Collections.ObjectModel;
using System.Diagnostics;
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
using StepInDev.Quiz.Desktop.Notifications;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly WebServerController _web;
    private readonly DesktopReviewServer? _reviewServer;
    private readonly DebounceGate _savedFadeGate = new();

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
        _web = new WebServerController(this, webServer);
        _reviewServer = reviewServer;
        Port = UiPreferences.DefaultPort;
        StartWebServerOnLaunch = UiPreferences.DefaultStartWebServerOnLaunch;
        IsInitializing = webServer is not null;
        QuizWorkspace = new QuizWorkspaceViewModel(this);
        CrosswordWorkspace = new CrosswordWorkspaceViewModel(this);
        CurrentPage = QuizWorkspace;
        _web.RebuildUrls();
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

    private static readonly string AppVersion = typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
    public string AppVersionText { get; } = $"v{AppVersion}";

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
            var services = await Task.Run(DesktopComposition.BuildServiceProviderAsync).ConfigureAwait(true);
            onServicesBuilt(services);
            Services.Attach(services);
            await _web.LoadUiPreferencesAsync().ConfigureAwait(true);
            await ReloadMarkScalesAsync().ConfigureAwait(true);
            await ShowWorkspaceAsync().ConfigureAwait(true);
            if (StartWebServerOnLaunch)
            {
                await _web.StartAsync().ConfigureAwait(true);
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
        GenerationDialogClosing.Bind(window, viewModel.ShouldCancelWindowClose);
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
        return viewModel.Result;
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
        GenerationDialogClosing.Bind(window, viewModel.ShouldCancelWindowClose);
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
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
        GenerationDialogClosing.Bind(window, viewModel.ShouldCancelWindowClose);
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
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
    private Task ConfigureFirewallAsync() => _web.ConfigureFirewallAsync();

    [RelayCommand(CanExecute = nameof(CanStartServer))]
    private Task StartServerAsync() => _web.StartAsync();

    [RelayCommand(CanExecute = nameof(CanStopServer))]
    private Task StopServerAsync() => _web.StopAsync();

    [RelayCommand(CanExecute = nameof(CanUseSelectedUrl))]
    private Task CopyUrlAsync() => _web.CopyUrlAsync();

    [RelayCommand(CanExecute = nameof(CanUseSelectedUrl))]
    private Task OpenUrlAsync() => _web.OpenUrlAsync();

    partial void OnPortChanged(decimal? value) => _web.OnPortChanged(value);

    [RelayCommand]
    private void ToggleStartWebServerOnLaunch() => _web.ToggleStartWebServerOnLaunch();

    partial void OnStartWebServerOnLaunchChanged(bool value) =>
        _web.OnStartWebServerOnLaunchChanged(value);

    partial void OnIsServerRunningChanged(bool value) => OnPropertyChanged(nameof(IsPortEnabled));

    private bool CanStartServer() => _web.CanStart();

    private bool CanStopServer() => _web.CanStop();

    private bool CanUseSelectedUrl() => _web.CanUseSelectedUrl();

    private bool CanConfigureFirewall() => _web.CanConfigureFirewall();

    internal void NotifyPortEnabledChanged() => OnPropertyChanged(nameof(IsPortEnabled));

    internal void NotifyCaughtError(Exception ex) =>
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

    /// <summary>
    /// Test seam (pair with <see cref="QuizWorkspaceViewModel.AttachEditorForTests"/>):
    /// attach a DI container so quiz/folder/UI preference helpers work without BootstrapAsync.
    /// </summary>
    internal void AttachServicesForTests(IServiceProvider services) => Services.Attach(services);
}
