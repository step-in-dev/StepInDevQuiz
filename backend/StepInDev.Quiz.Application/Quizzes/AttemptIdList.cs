namespace StepInDev.Quiz.Application.Quizzes;

public static class AttemptIdList
{
    public const string AttemptNotFoundMessage = "Попытка не найдена.";

    public static List<Guid> NormalizeOrThrow(IReadOnlyList<Guid> attemptIds)
    {
        ArgumentNullException.ThrowIfNull(attemptIds);
        if (attemptIds.Count == 0 || attemptIds.Contains(Guid.Empty))
        {
            throw new QuizAttemptInvalidException(AttemptNotFoundMessage);
        }

        return attemptIds.Distinct().ToList();
    }
}
