using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record QuizGenerationRequest(string Prompt, int QuestionCount);

public sealed record GeneratedQuiz(string Title, IReadOnlyList<QuestionDraft> Questions);

public interface IQuizGenerationService
{
    Task<GeneratedQuiz> Generate(
        QuizGenerationRequest request,
        LlmSettings settings,
        CancellationToken cancellationToken = default);
}
