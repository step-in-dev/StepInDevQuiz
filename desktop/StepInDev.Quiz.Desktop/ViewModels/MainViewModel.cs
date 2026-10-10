using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly IServiceProvider? _services;

    public MainViewModel()
        : this(null)
    {
    }

    public MainViewModel(IServiceProvider? services)
    {
        _services = services;
    }

    [ObservableProperty]
    public partial string HostStatus { get; set; } = "Остановлен";

    [ObservableProperty]
    public partial string ListenUrl { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ViewModelBase? CurrentPage { get; set; }

    public async Task InitializeAsync()
    {
        if (_services is null)
        {
            return;
        }

        await ShowWorkspaceAsync();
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

    public async Task ShowLlmSettingsAsync()
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return;
        }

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
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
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
        IProgress<LlmToolActivity>? toolProgress = null)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (CurrentPage is QuizWorkspaceViewModel workspace)
        {
            await workspace.EnsureCurrentSavedAsync();
        }

        using var scope = CreateScope();
        var settingsStore = scope.ServiceProvider.GetRequiredService<ILlmSettingsStore>();
        var generation = scope.ServiceProvider.GetRequiredService<IQuizGenerationService>();
        var drafts = scope.ServiceProvider.GetRequiredService<IQuizDraftService>();

        var settings = await settingsStore.Load();
        var generated = await generation.Generate(request, settings, toolProgress);
        var id = await drafts.Create();
        var existing = await drafts.GetById(id);
        await drafts.Save(existing with
        {
            Title = generated.Title,
            Questions = generated.Questions
        });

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

    private IServiceScope CreateScope()
    {
        if (_services is null)
        {
            throw new InvalidOperationException("Локальный сервер не запущен.");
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
