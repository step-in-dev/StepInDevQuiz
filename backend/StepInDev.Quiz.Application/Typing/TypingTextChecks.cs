using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

internal static class TypingTextChecks
{
    public static void EnsureReady(TypingText text)
    {
        var readiness = TypingReadiness.Check(text);
        if (!readiness.IsReady)
        {
            throw new TypingTextNotReadyException(
                "Текст ещё не готов к прохождению.",
                readiness.Issues);
        }
    }

    public static async Task<TypingAttempt> RequireAttemptForText(
        ITypingAttemptRepository attempts,
        Guid typingTextId,
        Guid? attemptId,
        CancellationToken cancellationToken)
    {
        if (attemptId is not Guid id || id == Guid.Empty)
        {
            throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        }

        var attempt = await attempts.GetById(id, cancellationToken)
            ?? throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        if (attempt.TypingTextId != typingTextId)
        {
            throw new QuizAttemptInvalidException("Попытка относится к другому тексту.");
        }

        return attempt;
    }
}
