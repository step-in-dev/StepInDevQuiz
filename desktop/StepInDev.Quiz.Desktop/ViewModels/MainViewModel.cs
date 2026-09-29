using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;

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

    public async Task<T> UseDraftServiceAsync<T>(Func<IQuizDraftService, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (_services is null)
        {
            throw new InvalidOperationException("The local host is not running.");
        }

        using var scope = _services.CreateScope();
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
}
