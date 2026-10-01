using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record GenerationDifficultyOption(QuizGenerationDifficulty Value, string Label);

public sealed record GenerationTypeMixOption(QuizGenerationTypeMix Value, string Label);

public partial class GenerateQuizViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;

    public GenerateQuizViewModel(MainViewModel shell)
    {
        _shell = shell;
        SelectedDifficultyOption = DifficultyOptions.First(option => option.Value == QuizGenerationService.DefaultDifficulty);
        SelectedTypeMixOption = TypeMixOptions.First(option => option.Value == QuizGenerationService.DefaultTypeMix);
    }

    public Action? CloseRequested { get; set; }

    public IReadOnlyList<string> LanguageOptions { get; } = ["English", "Russian", "Belarusian"];

    public IReadOnlyList<GenerationDifficultyOption> DifficultyOptions { get; } =
    [
        new(QuizGenerationDifficulty.Easy, "Easy"),
        new(QuizGenerationDifficulty.OnLevel, "On-level"),
        new(QuizGenerationDifficulty.Challenge, "Challenge")
    ];

    public IReadOnlyList<GenerationTypeMixOption> TypeMixOptions { get; } =
    [
        new(QuizGenerationTypeMix.Mix, "Mix of all types"),
        new(QuizGenerationTypeMix.SingleChoice, "Single choice only"),
        new(QuizGenerationTypeMix.MultipleChoice, "Multiple choice only"),
        new(QuizGenerationTypeMix.OpenText, "Short answer only"),
        new(QuizGenerationTypeMix.ChoiceOnly, "Choice questions only")
    ];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    public partial string Prompt { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    public partial string GradeLevel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Language { get; set; } = QuizGenerationService.DefaultLanguage;

    [ObservableProperty]
    public partial GenerationDifficultyOption SelectedDifficultyOption { get; set; }

    [ObservableProperty]
    public partial GenerationTypeMixOption SelectedTypeMixOption { get; set; }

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
            await _shell.GenerateQuizAndOpenAsync(new QuizGenerationRequest(
                Prompt,
                (int)QuestionCount,
                GradeLevel,
                Language,
                SelectedDifficultyOption.Value,
                SelectedTypeMixOption.Value));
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

    private bool CanGenerate() =>
        !IsBusy
        && !string.IsNullOrWhiteSpace(Prompt)
        && !string.IsNullOrWhiteSpace(GradeLevel);
}
