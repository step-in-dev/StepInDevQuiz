namespace StepInDev.Quiz.Application.Quizzes;

public static class RussianCopy
{
    public static string SubmittedAttemptsSample(int count) =>
        IsDativeSingular(count)
            ? $"По {count} завершённой попытке"
            : $"По {count} завершённым попыткам";

    public static bool IsDativeSingular(int count) =>
        count % 10 == 1 && count % 100 != 11;

    public static string Plural(int count, string one, string few, string many)
    {
        var abs = Math.Abs((long)count);
        var mod10 = abs % 10;
        var mod100 = abs % 100;
        if (mod10 == 1 && mod100 != 11)
        {
            return one;
        }

        return (mod10 is >= 2 and <= 4) && (mod100 is < 12 or > 14)
            ? few
            : many;
    }
}
