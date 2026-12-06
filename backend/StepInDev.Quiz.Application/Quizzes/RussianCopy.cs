namespace StepInDev.Quiz.Application.Quizzes;

public static class RussianCopy
{
    public static string SubmittedAttemptsSample(int count) =>
        IsDativeSingular(count)
            ? $"По {count} завершённой попытке"
            : $"По {count} завершённым попыткам";

    public static bool IsDativeSingular(int count) =>
        count % 10 == 1 && count % 100 != 11;

    public static string Pluralize(int count, string one, string few, string many)
    {
        var abs = Math.Abs((long)count);
        var lastTwo = abs % 100;
        if (lastTwo is >= 11 and <= 14)
        {
            return many;
        }

        return (abs % 10) switch
        {
            1 => one,
            >= 2 and <= 4 => few,
            _ => many
        };
    }

    public static string Questions(int count) =>
        $"{count} {Pluralize(count, "вопрос", "вопроса", "вопросов")}";

    public static string QuestionsShort(int count) => $"{count} вопр.";

    public static string Attempts(int count) =>
        $"{count} {Pluralize(count, "попытка", "попытки", "попыток")}";
}
