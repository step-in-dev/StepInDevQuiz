using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record GenerationDifficultyOption(QuizGenerationDifficulty Value, string Label);

public partial class GenerateQuizViewModel : QuizGenerationOptionsDialogViewModel
{
    public GenerateQuizViewModel(MainViewModel shell)
        : base(shell)
    {
    }

    internal Func<QuizGenerationRequest, IProgress<LlmToolActivity>?, CancellationToken, Task>? GenerateOverride { get; set; }

    public async Task LoadAsync() =>
        await LoadPreferencesAsync(ApplyPreferences);

    [RelayCommand(CanExecute = nameof(CanGenerate))]
    private Task GenerateAsync() =>
        RunOperationAsync("Генерация теста…", async (toolProgress, cancellationToken) =>
        {
            if (!await RememberPreferencesAsync(current => current with
                {
                    QuizMaterials = SelectedMaterials,
                    Difficulty = SelectedDifficultyOption.Value,
                    QuestionTypes = SelectedQuestionTypes(),
                    QuestionCount = ResolvedQuestionCount(),
                    AssignPoints = AssignPoints,
                    QuizPrompt = Prompt
                }))
            {
                return false;
            }

            var request = new QuizGenerationRequest(
                Prompt,
                ResolvedQuestionCount(),
                SelectedDifficultyOption.Value,
                SelectedQuestionTypes(),
                SelectedMaterials,
                AssignPoints);
            if (GenerateOverride is not null)
            {
                await GenerateOverride(request, toolProgress, cancellationToken);
            }
            else
            {
                await Shell.GenerateQuizAndOpenAsync(request, toolProgress, cancellationToken);
            }

            return true;
        });

    // NumericUpDown clears to null while editing; treat that as the default count.
    private int ResolvedQuestionCount() =>
        QuizGenerationService.ClampQuestionCount(QuestionCount is null ? 0 : (int)QuestionCount.Value);

    internal void ApplyPreferences(GenerationPreferences preferences)
    {
        ApplyCommonPreferences(preferences);
        var normalized = preferences.Normalized();
        QuestionCount = normalized.QuestionCount;
        Prompt = normalized.QuizPrompt;
    }

    protected override void NotifyBusyDependentCommands() => GenerateCommand.NotifyCanExecuteChanged();

    protected override void OnOptionsChanged() => GenerateCommand.NotifyCanExecuteChanged();

    private bool CanGenerate() =>
        !IsBusy
        && !string.IsNullOrWhiteSpace(Prompt)
        && SelectedQuestionTypes() != QuizGenerationQuestionTypes.None;
}
