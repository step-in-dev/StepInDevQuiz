using System.Diagnostics;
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
    public partial string HostStatus { get; set; } = "Stopped";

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

        await ShowLibraryAsync();
    }

    public async Task ShowLibraryAsync()
    {
        var library = new QuizLibraryViewModel(this);
        CurrentPage = library;
        await library.LoadAsync();
    }

    public void OpenEditor(QuizDraft draft)
    {
        CurrentPage = new QuizEditorViewModel(this, draft);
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

    public async Task GenerateQuizAndOpenAsync(
        QuizGenerationRequest request,
        IProgress<LlmToolActivity>? toolProgress = null)
    {
        ArgumentNullException.ThrowIfNull(request);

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

        OpenEditor(await drafts.GetById(id));
    }

    public string? GetLlmRequestLogPath()
    {
        using var scope = CreateScope();
        var path = scope.ServiceProvider.GetRequiredService<ILlmRequestLog>().FilePath;
        return string.IsNullOrWhiteSpace(path) ? null : path;
    }

    public void OpenLlmRequestLog()
    {
        var path = GetLlmRequestLogPath();
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException("The LLM request log is not configured.");
        }

        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                $"Generate a quiz to write the request log.{Environment.NewLine}{path}",
                path);
        }

        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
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

    private IServiceScope CreateScope()
    {
        if (_services is null)
        {
            throw new InvalidOperationException("The local host is not running.");
        }

        return _services.CreateScope();
    }

    private static async Task<string?> PickMaterialsFolderAsync(Window owner)
    {
        var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Materials folder",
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
