using StepInDev.Quiz.Application.Crosswords;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record GenerationPreferences(
    string MaterialsFolderPath,
    QuizGenerationDifficulty Difficulty = QuizGenerationService.DefaultDifficulty,
    QuizGenerationQuestionTypes QuestionTypes = QuizGenerationService.DefaultQuestionTypes,
    int QuestionCount = QuizGenerationService.DefaultQuestionCount,
    bool AssignPoints = true,
    int CrosswordWordCount = CrosswordLlmService.DefaultWordCount,
    string QuizPrompt = "",
    string CrosswordWordsPrompt = "",
    string CrosswordCluesPrompt = "")
{
    public static GenerationPreferences Empty { get; } = new(string.Empty);

    public GenerationPreferences Normalized()
    {
        return new GenerationPreferences(
            MaterialsFolderPath?.Trim() ?? string.Empty,
            NormalizeDifficulty(Difficulty),
            QuestionTypes & QuizGenerationQuestionTypes.All,
            QuizGenerationService.ClampQuestionCount(QuestionCount),
            AssignPoints,
            CrosswordLlmService.ClampWordCount(CrosswordWordCount),
            QuizPrompt?.Trim() ?? string.Empty,
            CrosswordWordsPrompt?.Trim() ?? string.Empty,
            CrosswordCluesPrompt?.Trim() ?? string.Empty);
    }

    private static QuizGenerationDifficulty NormalizeDifficulty(QuizGenerationDifficulty difficulty) =>
        Enum.IsDefined(difficulty)
            ? difficulty
            : QuizGenerationService.DefaultDifficulty;
}
