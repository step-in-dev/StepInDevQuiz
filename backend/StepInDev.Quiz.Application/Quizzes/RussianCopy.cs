namespace StepInDev.Quiz.Application.Quizzes;

public static class RussianCopy
{
    public static string SubmittedAttemptsSample(int count) =>
        IsDativeSingular(count)
            ? $"По {count} сданной попытке"
            : $"По {count} сданным попыткам";

    public static bool IsDativeSingular(int count) =>
        count % 10 == 1 && count % 100 != 11;
}
