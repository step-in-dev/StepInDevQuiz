using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record GenerationDifficultyOption(QuizGenerationDifficulty Value, string Label);

public partial class GenerateQuizViewModel : LlmGenerationDialogViewModel
{
    public GenerateQuizViewModel(MainViewModel shell)
        : base(shell)
    {
        SelectedDifficultyOption = DifficultyOptions.First(option => option.Value == QuizGenerationService.DefaultDifficulty);
    }

    internal Func<QuizGenerationRequest, IProgress<LlmToolActivity>?, CancellationToken, Task>? GenerateOverride { get; set; }

    public async Task LoadAsync() =>
        await LoadPreferencesAsync(ApplyPreferences);

    public IReadOnlyList<GenerationDifficultyOption> DifficultyOptions { get; } =
    [
        new(QuizGenerationDifficulty.Easy, "Лёгкая"),
        new(QuizGenerationDifficulty.OnLevel, "Средняя"),
        new(QuizGenerationDifficulty.Challenge, "Повышенная")
    ];

    public string SelectedTypesSummary
    {
        get
        {
            var labels = new List<string>(5);
            if (IncludeSingleChoice)
            {
                labels.Add("Один вариант");
            }

            if (IncludeMultipleChoice)
            {
                labels.Add("Несколько вариантов");
            }

            if (IncludeOpenText)
            {
                labels.Add("Краткий ответ");
            }

            if (IncludeOrder)
            {
                labels.Add("По порядку");
            }

            if (IncludeMatching)
            {
                labels.Add("Соответствие");
            }

            return labels.Count switch
            {
                0 => "Нет",
                5 => "Все типы",
                _ => string.Join(", ", labels)
            };
        }
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    public partial string Prompt { get; set; } = string.Empty;

    [ObservableProperty]
    public partial GenerationDifficultyOption SelectedDifficultyOption { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    [NotifyPropertyChangedFor(nameof(SelectedTypesSummary))]
    public partial bool IncludeSingleChoice { get; set; } = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    [NotifyPropertyChangedFor(nameof(SelectedTypesSummary))]
    public partial bool IncludeMultipleChoice { get; set; } = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    [NotifyPropertyChangedFor(nameof(SelectedTypesSummary))]
    public partial bool IncludeOpenText { get; set; } = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    [NotifyPropertyChangedFor(nameof(SelectedTypesSummary))]
    public partial bool IncludeOrder { get; set; } = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    [NotifyPropertyChangedFor(nameof(SelectedTypesSummary))]
    public partial bool IncludeMatching { get; set; } = true;

    [ObservableProperty]
    public partial decimal? QuestionCount { get; set; } = QuizGenerationService.DefaultQuestionCount;

    [ObservableProperty]
    public partial bool AssignPoints { get; set; } = true;

    [RelayCommand(CanExecute = nameof(CanGenerate))]
    private Task GenerateAsync() =>
        RunOperationAsync("Генерация теста…", async (toolProgress, cancellationToken) =>
        {
            if (!await RememberPreferencesAsync(current => current with
                {
                    MaterialsFolderPath = MaterialsFolderPath,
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
                MaterialsFolderOrNull,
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
        var normalized = preferences.Normalized();
        MaterialsFolderPath = normalized.MaterialsFolderPath;
        SelectedDifficultyOption = DifficultyOptions.FirstOrDefault(option => option.Value == normalized.Difficulty)
            ?? DifficultyOptions.First(option => option.Value == QuizGenerationService.DefaultDifficulty);
        QuestionCount = normalized.QuestionCount;
        AssignPoints = normalized.AssignPoints;
        Prompt = normalized.QuizPrompt;
        ApplyQuestionTypes(normalized.QuestionTypes);
    }

    private void ApplyQuestionTypes(QuizGenerationQuestionTypes types)
    {
        var selected = types == QuizGenerationQuestionTypes.None
            ? QuizGenerationService.DefaultQuestionTypes
            : types;
        IncludeSingleChoice = selected.HasFlag(QuizGenerationQuestionTypes.SingleChoice);
        IncludeMultipleChoice = selected.HasFlag(QuizGenerationQuestionTypes.MultipleChoice);
        IncludeOpenText = selected.HasFlag(QuizGenerationQuestionTypes.OpenText);
        IncludeOrder = selected.HasFlag(QuizGenerationQuestionTypes.Order);
        IncludeMatching = selected.HasFlag(QuizGenerationQuestionTypes.Matching);
    }

    protected override void NotifyBusyDependentCommands() => GenerateCommand.NotifyCanExecuteChanged();

    private bool CanGenerate() =>
        !IsBusy
        && !string.IsNullOrWhiteSpace(Prompt)
        && SelectedQuestionTypes() != QuizGenerationQuestionTypes.None;

    private QuizGenerationQuestionTypes SelectedQuestionTypes()
    {
        var types = QuizGenerationQuestionTypes.None;
        if (IncludeSingleChoice)
        {
            types |= QuizGenerationQuestionTypes.SingleChoice;
        }

        if (IncludeMultipleChoice)
        {
            types |= QuizGenerationQuestionTypes.MultipleChoice;
        }

        if (IncludeOpenText)
        {
            types |= QuizGenerationQuestionTypes.OpenText;
        }

        if (IncludeOrder)
        {
            types |= QuizGenerationQuestionTypes.Order;
        }

        if (IncludeMatching)
        {
            types |= QuizGenerationQuestionTypes.Matching;
        }

        return types;
    }
}
