using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public abstract partial class QuizGenerationOptionsDialogViewModel : LlmGenerationDialogViewModel
{
    protected QuizGenerationOptionsDialogViewModel(MainViewModel shell)
        : base(shell)
    {
        SelectedDifficultyOption = DifficultyOptions.First(
            option => option.Value == QuizGenerationService.DefaultDifficulty);
    }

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
    public partial string Prompt { get; set; } = string.Empty;

    [ObservableProperty]
    public partial GenerationDifficultyOption SelectedDifficultyOption { get; set; }

    [ObservableProperty]
    public partial bool IncludeSingleChoice { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeMultipleChoice { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeOpenText { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeOrder { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeMatching { get; set; } = true;

    [ObservableProperty]
    public partial decimal? QuestionCount { get; set; } = QuizGenerationService.DefaultQuestionCount;

    [ObservableProperty]
    public partial bool AssignPoints { get; set; } = true;

    partial void OnPromptChanged(string value) => OnOptionsChanged();

    partial void OnIncludeSingleChoiceChanged(bool value) => OnTypeFlagChanged();

    partial void OnIncludeMultipleChoiceChanged(bool value) => OnTypeFlagChanged();

    partial void OnIncludeOpenTextChanged(bool value) => OnTypeFlagChanged();

    partial void OnIncludeOrderChanged(bool value) => OnTypeFlagChanged();

    partial void OnIncludeMatchingChanged(bool value) => OnTypeFlagChanged();

    protected abstract void OnOptionsChanged();

    protected void ApplyCommonPreferences(GenerationPreferences preferences)
    {
        var normalized = preferences.Normalized();
        Materials.SetSelections(normalized.QuizMaterials);
        SelectedDifficultyOption = DifficultyOptions.FirstOrDefault(option => option.Value == normalized.Difficulty)
            ?? DifficultyOptions.First(option => option.Value == QuizGenerationService.DefaultDifficulty);
        AssignPoints = normalized.AssignPoints;
        ApplyQuestionTypes(normalized.QuestionTypes);
    }

    protected QuizGenerationQuestionTypes SelectedQuestionTypes()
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

    private void OnTypeFlagChanged()
    {
        OnPropertyChanged(nameof(SelectedTypesSummary));
        OnOptionsChanged();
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
}
