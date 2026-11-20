using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Notifications;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Hosting;
using StepInDev.Quiz.Desktop.Network;
using StepInDev.Quiz.Desktop.Notifications;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Hosting;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private IServiceProvider? _services;
    private readonly DesktopWebServer? _webServer;
    private readonly DebounceGate _portSave = new();
    private readonly DebounceGate _savedFadeGate = new();
    private bool _suppressPortSave;
    private bool _suppressStartWebServerOnLaunchSave;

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
        QuizWorkspace = new QuizWorkspaceViewModel(this);
        CrosswordWorkspace = new CrosswordWorkspaceViewModel(this);
        CurrentPage = QuizWorkspace;
        RebuildUrls();
    }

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
            _services = services;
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

    public async Task<Guid?> ShowCrosswordGeneratorAsync(Guid? folderId)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var viewModel = new CrosswordViewModel(this, folderId);
        var window = new CrosswordWindow
        {
            DataContext = viewModel
        };
        viewModel.CloseRequested = window.Close;
        await window.ShowDialog(owner);
        return viewModel.SavedId;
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
        viewModel.ConfirmAsync = (title, message) => ConfirmAsync(window, title, message);
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
    }

    public async Task ReloadMarkScalesAsync()
    {
        var scales = await UseMarkScaleServiceAsync(service => service.List());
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

    public static async Task<CrosswordPackageImportSelection?> ShowImportCrosswordPackageAsync(
        CrosswordPackageDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var viewModel = new ImportCrosswordPackageViewModel(document);
        var window = new ImportCrosswordPackageWindow
        {
            DataContext = viewModel
        };
        CrosswordPackageImportSelection? selection = null;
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

        await QuizWorkspace.EnsureCurrentSavedAsync();
        var folderId = QuizWorkspace.GetTargetFolderId();

        cancellationToken.ThrowIfCancellationRequested();

        using var scope = CreateScope();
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
        viewModel.PickFolderAsync = () => PickMaterialsFolderAsync(owner);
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

        using var scope = CreateScope();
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

    public async Task<T> UseQuizServiceAsync<T>(Func<IQuizService, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IQuizService>();
        return await action(service);
    }

    public Task UseQuizServiceAsync(Func<IQuizService, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return UseQuizServiceAsync(async service =>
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

    public async Task<T> UseCrosswordServiceAsync<T>(Func<ICrosswordService, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<ICrosswordService>();
        return await action(service);
    }

    public Task UseCrosswordServiceAsync(Func<ICrosswordService, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return UseCrosswordServiceAsync(async service =>
        {
            await action(service);
            return 0;
        });
    }

    public async Task<T> UseCrosswordFolderServiceAsync<T>(Func<ICrosswordFolderService, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<ICrosswordFolderService>();
        return await action(service);
    }

    public Task UseCrosswordFolderServiceAsync(Func<ICrosswordFolderService, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return UseCrosswordFolderServiceAsync(async service =>
        {
            await action(service);
            return 0;
        });
    }

    public async Task<T> UseCrosswordPackageServiceAsync<T>(Func<ICrosswordPackageService, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<ICrosswordPackageService>();
        return await action(service);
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

    public async Task<T> UseImageServiceAsync<T>(Func<IQuizImageService, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IQuizImageService>();
        return await action(service);
    }

    public Task UseImageServiceAsync(Func<IQuizImageService, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return UseImageServiceAsync(async service =>
        {
            await action(service);
            return 0;
        });
    }

    public static async Task<string?> PickOpenImagePathAsync()
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Выбор изображения",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Изображения")
                {
                    Patterns = ["*.png", "*.jpg", "*.jpeg", "*.gif", "*.bmp", "*.webp"]
                }
            ]
        });

        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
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

    public static async Task<string?> PickSaveCrosswordPackagePathAsync(string suggestedFileName)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Экспорт кроссвордов",
            SuggestedFileName = suggestedFileName,
            DefaultExtension = "sidcross",
            FileTypeChoices =
            [
                new FilePickerFileType("Пакет StepInDev кроссвордов")
                {
                    Patterns = ["*.sidcross"]
                }
            ]
        });

        return file?.TryGetLocalPath();
    }

    public static async Task<string?> PickOpenCrosswordPackagePathAsync()
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Импорт кроссвордов",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Пакет StepInDev кроссвордов")
                {
                    Patterns = ["*.sidcross"]
                }
            ]
        });

        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public static async Task CopyTextToClipboardAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var owner = GetOwnerWindow();
        var clipboard = TopLevel.GetTopLevel(owner)?.Clipboard;
        if (clipboard is null)
        {
            return;
        }

        await clipboard.SetTextAsync(text);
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

    public async Task<T> UseNewQuizDefaultsStoreAsync<T>(Func<INewQuizDefaultsStore, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<INewQuizDefaultsStore>();
        return await action(store);
    }

    public Task UseNewQuizDefaultsStoreAsync(Func<INewQuizDefaultsStore, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return UseNewQuizDefaultsStoreAsync(async store =>
        {
            await action(store);
            return 0;
        });
    }

    public async Task<T> UseMarkScaleServiceAsync<T>(Func<IMarkScaleService, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var scope = CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IMarkScaleService>();
        return await action(service);
    }

    public Task UseMarkScaleServiceAsync(Func<IMarkScaleService, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return UseMarkScaleServiceAsync(async service =>
        {
            await action(service);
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

        return await ConfirmAsync(owner, title, message);
    }

    public static async Task<bool> ConfirmAsync(Window owner, string title, string message)
    {
        ArgumentNullException.ThrowIfNull(owner);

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

    partial void OnStartWebServerOnLaunchChanged(bool value)
    {
        if (_suppressStartWebServerOnLaunchSave || _services is null)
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

    private async Task PersistStartWebServerOnLaunchAsync(bool startWebServerOnLaunch)
    {
        try
        {
            await UseUiPreferencesStoreAsync(store =>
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
    /// attach a DI container so quiz/folder/UI preference helpers work without BootstrapAsync.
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
}
