namespace StepInDev.Quiz.Application.Quizzes;

public sealed record GenerationPreferences(
    string MaterialsFolderPath,
    QuizGenerationDifficulty Difficulty = QuizGenerationService.DefaultDifficulty,
    QuizGenerationQuestionTypes QuestionTypes = QuizGenerationService.DefaultQuestionTypes,
    int QuestionCount = QuizGenerationService.DefaultQuestionCount,
    bool AssignPoints = true)
{
    public static GenerationPreferences Empty { get; } = new(string.Empty);

    public GenerationPreferences Normalized()
    {
        return new GenerationPreferences(
            MaterialsFolderPath?.Trim() ?? string.Empty,
            NormalizeDifficulty(Difficulty),
            QuestionTypes & QuizGenerationQuestionTypes.All,
            QuizGenerationService.ClampQuestionCount(QuestionCount),
            AssignPoints);
    }

    private static QuizGenerationDifficulty NormalizeDifficulty(QuizGenerationDifficulty difficulty) =>
        Enum.IsDefined(difficulty)
            ? difficulty
            : QuizGenerationService.DefaultDifficulty;
}
