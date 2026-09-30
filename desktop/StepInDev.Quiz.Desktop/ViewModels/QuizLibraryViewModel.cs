using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class QuizLibraryViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;

    public QuizLibraryViewModel(MainViewModel shell)
    {
        _shell = shell;
    }

    public ObservableCollection<QuizListItemViewModel> Quizzes { get; } = [];

    [ObservableProperty]
    public partial QuizListItemViewModel? SelectedQuiz { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public async Task LoadAsync()
    {
        try
        {
            var items = await _shell.UseDraftServiceAsync(service => service.List());
            Quizzes.Clear();
            foreach (var item in items)
            {
                Quizzes.Add(new QuizListItemViewModel(item));
            }

            Status = string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private async Task NewQuizAsync()
    {
        try
        {
            var id = await _shell.UseDraftServiceAsync(service => service.Create());
            var draft = await _shell.UseDraftServiceAsync(service => service.GetById(id));
            _shell.OpenEditor(draft);
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private async Task GenerateQuizAsync()
    {
        try
        {
            await _shell.ShowGenerateQuizAsync();
            Status = string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private async Task OpenSettingsAsync()
    {
        try
        {
            await _shell.ShowLlmSettingsAsync();
            Status = string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(CanOpen))]
    private async Task OpenQuizAsync()
    {
        if (SelectedQuiz is null)
        {
            return;
        }

        try
        {
            var draft = await _shell.UseDraftServiceAsync(service => service.GetById(SelectedQuiz.Id));
            _shell.OpenEditor(draft);
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(CanTakeInBrowser))]
    private void TakeInBrowser()
    {
        if (SelectedQuiz is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_shell.ListenUrl))
        {
            Status = "The local host is not running.";
            return;
        }

        var url = $"{_shell.ListenUrl.TrimEnd('/')}/take/{SelectedQuiz.Id}";
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            Status = string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    private bool CanOpen() => SelectedQuiz is not null;

    private bool CanTakeInBrowser() => SelectedQuiz is not null && !string.IsNullOrWhiteSpace(_shell.ListenUrl);

    partial void OnSelectedQuizChanged(QuizListItemViewModel? value)
    {
        OpenQuizCommand.NotifyCanExecuteChanged();
        TakeInBrowserCommand.NotifyCanExecuteChanged();
    }
}
