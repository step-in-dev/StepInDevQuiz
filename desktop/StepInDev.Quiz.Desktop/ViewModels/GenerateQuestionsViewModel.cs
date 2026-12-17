using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class GenerateQuestionsViewModel : QuizGenerationOptionsDialogViewModel
{
    private readonly QuizContent _existingQuiz;
    private int _preferredAdditionalQuestionCount = QuizGenerationService.DefaultAdditionalQuestionCount;

    public GenerateQuestionsViewModel(MainViewModel shell, QuizContent existingQuiz, int existingAttemptCount = 0)
        : base(shell)
    {
        ArgumentNullException.ThrowIfNull(existingQuiz);
        _existingQuiz = existingQuiz;
        QuizTitle = string.IsNullOrWhiteSpace(existingQuiz.Title) ? "Без названия" : existingQuiz.Title.Trim();
        ExistingQuestionCount = existingQuiz.Questions.Count;
        ExistingUsableQuestionCount = existingQuiz.Questions.Count(question => !string.IsNullOrWhiteSpace(question.Prompt));
        ExistingAttemptCount = Math.Max(0, existingAttemptCount);
        MaxQuestionCount = Math.Min(
            QuizGenerationService.MaxQuestionCount,
            Math.Max(0, QuizLimits.MaxQuestionsPerQuiz - ExistingQuestionCount));
        EmptyQuestionCountFallback = Math.Min(
            QuizGenerationService.DefaultAdditionalQuestionCount,
            Math.Max(1, MaxQuestionCount));
        QuestionCount = EmptyQuestionCountFallback;
        HeaderSummary = ExistingQuestionCount == 0
            ? $"«{QuizTitle}» · пока нет вопросов"
            : $"«{QuizTitle}» · сейчас {ExistingQuestionCount} {RussianCopy.Plural(ExistingQuestionCount, "вопрос", "вопроса", "вопросов")}";
        ShowAttemptsWarning = ExistingAttemptCount > 0;
        AttemptsWarningText = ShowAttemptsWarning
            ? $"У теста уже есть {ExistingAttemptCount} {RussianCopy.Plural(ExistingAttemptCount, "результат", "результата", "результатов")}. Завершённые попытки не изменятся; если тест проходят сейчас, новые вопросы повлияют на текущий результат."
            : string.Empty;
        IsPromptOptional = ExistingUsableQuestionCount > 0;
        PromptLabel = IsPromptOptional ? "Пожелания (необязательно)" : "Тема и акцент";
        PromptPlaceholder = IsPromptOptional
            ? "Например: добавь вопросы на вложенные циклы и поиск ошибок. Если оставить пустым — продолжим текущую тему теста."
            : "Эквивалентные дроби и упрощение, включая текстовые задачи";
    }

    public string QuizTitle { get; }

    public int ExistingQuestionCount { get; }

    public int ExistingUsableQuestionCount { get; }

    public int ExistingAttemptCount { get; }

    public int MaxQuestionCount { get; }

    public decimal EmptyQuestionCountFallback { get; }

    public string HeaderSummary { get; }

    public bool ShowAttemptsWarning { get; }

    public string AttemptsWarningText { get; }

    public bool IsPromptOptional { get; }

    public string PromptLabel { get; }

    public string PromptPlaceholder { get; }

    public GeneratedQuestionsResult? Result { get; private set; }

    internal Func<QuizQuestionAdditionRequest, IProgress<LlmToolActivity>?, CancellationToken, Task<GeneratedQuestionsResult>>? GenerateOverride { get; set; }

    public async Task LoadAsync() =>
        await LoadPreferencesAsync(ApplyPreferences);

    [RelayCommand(CanExecute = nameof(CanGenerate))]
    private Task GenerateAsync() =>
        RunOperationAsync("Генерация вопросов…", async (toolProgress, cancellationToken) =>
        {
            if (!await RememberPreferencesAsync(current => current with
                {
                    QuizMaterials = SelectedMaterials,
                    Difficulty = SelectedDifficultyOption.Value,
                    QuestionTypes = SelectedQuestionTypes(),
                    AdditionalQuestionCount = AdditionalQuestionCountToPersist(),
                    AssignPoints = AssignPoints
                }))
            {
                return false;
            }

            var request = new QuizQuestionAdditionRequest(
                _existingQuiz,
                Prompt,
                ResolvedQuestionCount(),
                SelectedDifficultyOption.Value,
                SelectedQuestionTypes(),
                SelectedMaterials,
                AssignPoints);
            Result = GenerateOverride is not null
                ? await GenerateOverride(request, toolProgress, cancellationToken)
                : await GenerateAdditionalQuestionsAsync(request, toolProgress, cancellationToken);
            return true;
        });

    protected override void NotifyBusyDependentCommands() => GenerateCommand.NotifyCanExecuteChanged();

    protected override void OnOptionsChanged() => GenerateCommand.NotifyCanExecuteChanged();

    private bool CanGenerate() =>
        !IsBusy
        && MaxQuestionCount > 0
        && SelectedQuestionTypes() != QuizGenerationQuestionTypes.None
        && HasRequiredPrompt();

    private bool HasRequiredPrompt() =>
        IsPromptOptional || !string.IsNullOrWhiteSpace(Prompt);

    private int ResolvedQuestionCount() =>
        QuizGenerationService.ClampAdditionalQuestionCount(
            QuestionCount is null ? 0 : (int)QuestionCount.Value,
            MaxQuestionCount);

    private int AdditionalQuestionCountToPersist()
    {
        var resolved = ResolvedQuestionCount();
        var preferred = QuizGenerationService.ClampAdditionalQuestionCount(
            _preferredAdditionalQuestionCount,
            QuizGenerationService.MaxQuestionCount);
        if (resolved < preferred && resolved == MaxQuestionCount)
        {
            return preferred;
        }

        return resolved;
    }

    private void ApplyPreferences(GenerationPreferences preferences)
    {
        ApplyCommonPreferences(preferences);
        var normalized = preferences.Normalized();
        _preferredAdditionalQuestionCount = normalized.AdditionalQuestionCount;
        QuestionCount = Math.Min(normalized.AdditionalQuestionCount, Math.Max(1, MaxQuestionCount));
        Prompt = string.Empty;
    }

    private async Task<GeneratedQuestionsResult> GenerateAdditionalQuestionsAsync(
        QuizQuestionAdditionRequest request,
        IProgress<LlmToolActivity>? toolProgress,
        CancellationToken cancellationToken)
    {
        using var scope = Shell.Services.CreateScope();
        var settingsStore = scope.ServiceProvider.GetRequiredService<ILlmSettingsStore>();
        var generation = scope.ServiceProvider.GetRequiredService<IQuizGenerationService>();
        var settings = await settingsStore.Load(cancellationToken);
        return await generation.GenerateAdditionalQuestions(
            request,
            settings,
            toolProgress,
            cancellationToken);
    }
}
