using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Quizzes;

public enum QuizGenerationDifficulty
{
    Easy = 0,
    OnLevel = 1,
    Challenge = 2,
    Mixed = 3
}

[Flags]
public enum QuizGenerationQuestionTypes
{
    None = 0,
    SingleChoice = 1,
    MultipleChoice = 2,
    OpenText = 4,
    All = SingleChoice | MultipleChoice | OpenText
}

public sealed record QuizGenerationRequest(
    string Prompt,
    int QuestionCount,
    string GradeLevel,
    QuizGenerationDifficulty Difficulty,
    QuizGenerationQuestionTypes QuestionTypes,
    string? MaterialsFolderPath = null);

public sealed record GeneratedQuiz(string Title, IReadOnlyList<QuestionDraft> Questions);

public interface IQuizGenerationService
{
    Task<GeneratedQuiz> Generate(
        QuizGenerationRequest request,
        LlmSettings settings,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default);
}
