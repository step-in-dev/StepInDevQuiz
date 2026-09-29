using System.Collections.ObjectModel;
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

    private bool CanOpen() => SelectedQuiz is not null;

    partial void OnSelectedQuizChanged(QuizListItemViewModel? value)
    {
        OpenQuizCommand.NotifyCanExecuteChanged();
    }
}
