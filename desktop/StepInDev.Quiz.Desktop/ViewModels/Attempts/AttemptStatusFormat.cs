using System.Globalization;
using Avalonia.Controls;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal static class AttemptStatusFormat
{
    public static bool HasQuestionProgress(
        QuizAttemptStatus status,
        int? currentQuestion,
        int? questionCount) =>
        status == QuizAttemptStatus.Opened
        && currentQuestion is >= 1
        && questionCount is >= 1;

    public static string FormatText(
        QuizAttemptStatus status,
        int? currentQuestion,
        int? questionCount)
    {
        if (status == QuizAttemptStatus.Submitted)
        {
            return "Завершено";
        }

        if (HasQuestionProgress(status, currentQuestion, questionCount)
            && currentQuestion is int current
            && questionCount is int count)
        {
            return string.Create(
                CultureInfo.CurrentCulture,
                $"Вопрос {Math.Min(current, count)}/{count}");
        }

        return "В процессе";
    }

    public static string? FormatTooltip(
        QuizAttemptStatus status,
        int? currentQuestion,
        int? questionCount)
    {
        if (!HasQuestionProgress(status, currentQuestion, questionCount)
            || currentQuestion is not int current
            || questionCount is not int count)
        {
            return null;
        }

        return string.Create(
            CultureInfo.CurrentCulture,
            $"В процессе — вопрос {Math.Min(current, count)} из {count}");
    }

    public static GridLength ProgressFill(
        QuizAttemptStatus status,
        int? currentQuestion,
        int? questionCount)
    {
        if (!TryResolveClampedProgress(status, currentQuestion, questionCount, out var clamped, out _))
        {
            return new GridLength(0, GridUnitType.Star);
        }

        return new GridLength(clamped, GridUnitType.Star);
    }

    public static GridLength ProgressRemainder(
        QuizAttemptStatus status,
        int? currentQuestion,
        int? questionCount)
    {
        if (!TryResolveClampedProgress(status, currentQuestion, questionCount, out var clamped, out var count))
        {
            return new GridLength(1, GridUnitType.Star);
        }

        return new GridLength(Math.Max(count - clamped, 0.001), GridUnitType.Star);
    }

    private static bool TryResolveClampedProgress(
        QuizAttemptStatus status,
        int? currentQuestion,
        int? questionCount,
        out int clamped,
        out int count)
    {
        clamped = 0;
        count = 0;
        if (!HasQuestionProgress(status, currentQuestion, questionCount)
            || currentQuestion is not int current
            || questionCount is not int total)
        {
            return false;
        }

        count = total;
        clamped = Math.Min(current, total);
        return true;
    }
}
