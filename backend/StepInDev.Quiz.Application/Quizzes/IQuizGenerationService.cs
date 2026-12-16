using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Quizzes;

public enum QuizGenerationDifficulty
{
    Easy = 0,
    OnLevel = 1,
    Challenge = 2
}

[Flags]
public enum QuizGenerationQuestionTypes
{
    None = 0,
    SingleChoice = 1,
    MultipleChoice = 2,
    OpenText = 4,
    Order = 8,
    Matching = 16,
    All = SingleChoice | MultipleChoice | OpenText | Order | Matching
}

public sealed record QuizGenerationRequest(
    string Prompt,
    int QuestionCount,
    QuizGenerationDifficulty Difficulty,
    QuizGenerationQuestionTypes QuestionTypes,
    IReadOnlyList<MaterialSelection>? Materials = null,
    bool AssignPoints = true);

public sealed record GeneratedQuiz(string Title, IReadOnlyList<QuestionContent> Questions);

public sealed record QuizQuestionAdditionRequest(
    QuizContent ExistingQuiz,
    string Prompt,
    int QuestionCount,
    QuizGenerationDifficulty Difficulty,
    QuizGenerationQuestionTypes QuestionTypes,
    IReadOnlyList<MaterialSelection>? Materials = null,
    bool AssignPoints = true);

public sealed record GeneratedQuestionsResult(
    IReadOnlyList<QuestionContent> Questions,
    int RequestedCount);

public interface IQuizGenerationService
{
    Task<GeneratedQuiz> Generate(
        QuizGenerationRequest request,
        LlmSettings settings,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default);

    Task<GeneratedQuestionsResult> GenerateAdditionalQuestions(
        QuizQuestionAdditionRequest request,
        LlmSettings settings,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default);
}
