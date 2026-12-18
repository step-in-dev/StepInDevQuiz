using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class CreateVariantViewModel : LlmGenerationDialogViewModel
{
    private readonly Guid _quizId;

    public CreateVariantViewModel(
        MainViewModel shell,
        Guid quizId,
        string sourceTitle,
        int imageQuestionCount = 0,
        int totalQuestionCount = 0)
        : base(shell)
    {
        _quizId = quizId;
        SourceTitle = string.IsNullOrWhiteSpace(sourceTitle) ? "Без названия" : sourceTitle.Trim();
        ImageQuestionCount = Math.Max(0, imageQuestionCount);
        TotalQuestionCount = Math.Max(0, totalQuestionCount);
        ImageQuestionsWarningText = FormatImageQuestionsWarning(ImageQuestionCount, TotalQuestionCount);
    }

    internal Func<Guid, IReadOnlyList<MaterialSelection>?, IProgress<LlmToolActivity>?, CancellationToken, Task>? CreateOverride { get; set; }

    public async Task LoadAsync() =>
        await LoadPreferencesAsync(preferences => Materials.SetSelections(preferences.QuizMaterials));

    [ObservableProperty]
    public partial string SourceTitle { get; set; }

    public int ImageQuestionCount { get; }

    public int TotalQuestionCount { get; }

    public bool AllQuestionsHaveImages => TotalQuestionCount > 0 && ImageQuestionCount >= TotalQuestionCount;

    public bool ShowImageQuestionsWarning => ImageQuestionCount > 0;

    public string ImageQuestionsWarningText { get; }

    internal static async Task<(int ImageQuestionCount, int TotalQuestionCount)> LoadSourceCountsAsync(
        DesktopServices services,
        Guid quizId,
        CancellationToken cancellationToken = default)
    {
        var source = await services.For<IQuizService>().UseAsync(
            service => service.GetById(quizId, cancellationToken));
        var imageCount = source.Questions.Count(question => !string.IsNullOrWhiteSpace(question.ImageId));
        return (imageCount, source.Questions.Count);
    }

    internal static string FormatImageQuestionsWarning(int imageQuestionCount, int totalQuestionCount)
    {
        if (imageQuestionCount <= 0)
        {
            return string.Empty;
        }

        if (totalQuestionCount > 0 && imageQuestionCount >= totalQuestionCount)
        {
            return "Все вопросы этого теста содержат изображение — создать вариант нельзя.";
        }

        var lastDigit = imageQuestionCount % 10;
        var lastTwoDigits = imageQuestionCount % 100;
        if (lastDigit == 1 && lastTwoDigits != 11)
        {
            return $"{imageQuestionCount} вопрос с изображением перенесётся в новый вариант без изменений.";
        }

        if (lastDigit is >= 2 and <= 4 && lastTwoDigits is < 12 or > 14)
        {
            return $"{imageQuestionCount} вопроса с изображением перенесутся в новый вариант без изменений.";
        }

        return $"{imageQuestionCount} вопросов с изображением перенесутся в новый вариант без изменений.";
    }

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private Task CreateAsync() =>
        RunOperationAsync("Создание варианта…", async (toolProgress, cancellationToken) =>
        {
            if (!await RememberPreferencesAsync(current => current with { QuizMaterials = SelectedMaterials }))
            {
                return false;
            }

            if (CreateOverride is not null)
            {
                await CreateOverride(_quizId, SelectedMaterials, toolProgress, cancellationToken);
            }
            else
            {
                await Shell.CreateVariantAndOpenAsync(_quizId, SelectedMaterials, toolProgress, cancellationToken);
            }

            return true;
        });

    protected override void NotifyBusyDependentCommands() => CreateCommand.NotifyCanExecuteChanged();

    private bool CanCreate() => !IsBusy && !AllQuestionsHaveImages;
}
