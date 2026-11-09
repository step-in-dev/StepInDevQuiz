using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record MarkScaleContent(
    Guid Id,
    string Name,
    IReadOnlyList<MarkScaleBand> Bands,
    bool IsDefaultForNewQuizzes = false)
{
    public string? Resolve(int percentage) => MarkScale.Resolve(percentage, Bands);
}
