using System.Globalization;
using System.Text;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public static class LibraryItemFormatting
{
    private const string Separator = " · ";

    public static string FormatShortDate(DateTimeOffset value, DateTimeOffset now)
    {
        var local = value.ToLocalTime();
        var format = local.Year == now.ToLocalTime().Year ? "d MMM" : "d MMM yyyy";
        return local.ToString(format, CultureInfo.CurrentCulture).Replace(".", string.Empty, StringComparison.Ordinal);
    }

    public static string FormatFullDateTime(DateTimeOffset value) =>
        value.ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);

    public static string FormatQuizSubtitle(
        QuizMode mode,
        DateTimeOffset updatedAt,
        DateTimeOffset? lastAttemptAt,
        int questionCount,
        int attemptCount,
        DateTimeOffset now)
    {
        var date = lastAttemptAt is DateTimeOffset lastAt
            ? "пров. " + FormatShortDate(lastAt, now)
            : "обнов. " + FormatShortDate(updatedAt, now);
        var questions = RussianCopy.QuestionsShort(questionCount);
        if (mode == QuizMode.Practice)
        {
            return $"Практика{Separator}{date}{Separator}{questions}";
        }

        return attemptCount > 0
            ? $"{date}{Separator}{questions}{Separator}{RussianCopy.Attempts(attemptCount)}"
            : $"{date}{Separator}{questions}";
    }

    public static string FormatQuizToolTip(
        string displayTitle,
        QuizMode mode,
        DateTimeOffset? createdAt,
        DateTimeOffset updatedAt,
        DateTimeOffset? lastAttemptAt,
        int questionCount,
        int attemptCount,
        string code)
    {
        var text = new StringBuilder(displayTitle);
        var modeLabel = mode == QuizMode.Practice ? "Практика" : "Контроль";
        text.Append('\n').Append("Режим: ").Append(modeLabel)
            .Append(Separator).Append(RussianCopy.Questions(questionCount));
        if (mode != QuizMode.Practice || attemptCount > 0)
        {
            text.Append(Separator).Append(RussianCopy.Attempts(attemptCount));
        }

        if (lastAttemptAt is DateTimeOffset lastAt)
        {
            text.Append('\n').Append("Проведён: ").Append(FormatFullDateTime(lastAt));
        }

        AppendDatesAndCode(text, createdAt, updatedAt, code);
        return text.ToString();
    }

    public static string FormatCrosswordSubtitle(DateTimeOffset updatedAt, DateTimeOffset now) =>
        "обнов. " + FormatShortDate(updatedAt, now);

    public static string FormatCrosswordToolTip(
        string displayTitle,
        DateTimeOffset? createdAt,
        DateTimeOffset updatedAt,
        string code)
    {
        var text = new StringBuilder(displayTitle);
        AppendDatesAndCode(text, createdAt, updatedAt, code);
        return text.ToString();
    }

    private static void AppendDatesAndCode(
        StringBuilder text,
        DateTimeOffset? createdAt,
        DateTimeOffset updatedAt,
        string code)
    {
        text.Append('\n').Append("Изменён: ").Append(FormatFullDateTime(updatedAt));
        if (createdAt is DateTimeOffset created)
        {
            text.Append(Separator).Append("Создан: ").Append(FormatFullDateTime(created));
        }

        if (!string.IsNullOrWhiteSpace(code))
        {
            text.Append('\n').Append("Код: ").Append(code);
        }
    }
}
