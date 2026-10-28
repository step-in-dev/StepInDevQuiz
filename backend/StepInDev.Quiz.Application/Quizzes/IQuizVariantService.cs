using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record QuizVariantRequest(
    QuizContent Source,
    string? MaterialsFolderPath = null);

public sealed record QuizVariantResult(
    GeneratedQuiz Quiz,
    int CopiedImageQuestions);

public interface IQuizVariantService
{
    Task<QuizVariantResult> CreateVariant(
        QuizVariantRequest request,
        LlmSettings settings,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default);
}
