using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class GenerateQuizViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;

    public GenerateQuizViewModel(MainViewModel shell)
    {
        _shell = shell;
    }

    public Action? CloseRequested { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    public partial string Prompt { get; set; } = string.Empty;

    [ObservableProperty]
    public partial decimal QuestionCount { get; set; } = QuizGenerationService.DefaultQuestionCount;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [RelayCommand(CanExecute = nameof(CanGenerate))]
    private async Task GenerateAsync()
    {
        IsBusy = true;
        Status = "Generating quiz…";
        try
        {
            await _shell.GenerateQuizAndOpenAsync(Prompt, (int)QuestionCount);
            CloseRequested?.Invoke();
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        if (!IsBusy)
        {
            CloseRequested?.Invoke();
        }
    }

    private bool CanGenerate() => !IsBusy && !string.IsNullOrWhiteSpace(Prompt);
}
