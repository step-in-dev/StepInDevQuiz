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
        int? questionCount) =>
        ProgressLength(HasQuestionProgress(status, currentQuestion, questionCount), currentQuestion, questionCount, isFill: true);

    public static GridLength ProgressRemainder(
        QuizAttemptStatus status,
        int? currentQuestion,
        int? questionCount) =>
        ProgressLength(HasQuestionProgress(status, currentQuestion, questionCount), currentQuestion, questionCount, isFill: false);

    public static string FormatTypingStatusText(
        QuizAttemptStatus status,
        int? typedChars,
        int? totalChars)
    {
        if (status == QuizAttemptStatus.Submitted)
        {
            return "Завершено";
        }

        if (HasTypingProgress(status, typedChars, totalChars)
            && typedChars is int typed
            && totalChars is int total)
        {
            var pct = (int)Math.Round(Math.Min(typed, total) / (double)total * 100d, MidpointRounding.AwayFromZero);
            return string.Create(CultureInfo.CurrentCulture, $"Печатает · {pct}%");
        }

        return "Открыт";
    }

    public static string? FormatTypingStatusTooltip(
        QuizAttemptStatus status,
        int? typedChars,
        int? totalChars)
    {
        if (!HasTypingProgress(status, typedChars, totalChars)
            || typedChars is not int typed
            || totalChars is not int total)
        {
            return null;
        }

        return string.Create(
            CultureInfo.CurrentCulture,
            $"Печатает — {Math.Min(typed, total)} из {total} зн.");
    }

    public static bool HasTypingProgress(
        QuizAttemptStatus status,
        int? typedChars,
        int? totalChars) =>
        status == QuizAttemptStatus.Opened
        && typedChars is > 0
        && totalChars is > 0;

    public static GridLength TypingProgressFill(
        QuizAttemptStatus status,
        int? typedChars,
        int? totalChars) =>
        ProgressLength(HasTypingProgress(status, typedChars, totalChars), typedChars, totalChars, isFill: true);

    public static GridLength TypingProgressRemainder(
        QuizAttemptStatus status,
        int? typedChars,
        int? totalChars) =>
        ProgressLength(HasTypingProgress(status, typedChars, totalChars), typedChars, totalChars, isFill: false);

    public static string FormatClientComputer(string? clientHostName, string? clientIpAddress)
    {
        if (!string.IsNullOrWhiteSpace(clientHostName))
        {
            var dot = clientHostName.IndexOf('.');
            return dot > 0 ? clientHostName[..dot] : clientHostName;
        }

        return string.IsNullOrWhiteSpace(clientIpAddress) ? "—" : clientIpAddress;
    }

    public static string? FormatClientComputerTooltip(string? clientHostName, string? clientIpAddress)
    {
        var hasHost = !string.IsNullOrWhiteSpace(clientHostName);
        var hasIp = !string.IsNullOrWhiteSpace(clientIpAddress);
        if (hasHost && hasIp)
        {
            return $"{clientHostName}{Environment.NewLine}{clientIpAddress}";
        }

        if (hasHost)
        {
            return clientHostName;
        }

        return hasIp ? clientIpAddress : null;
    }

    public static string FormatDisplayTime(DateTimeOffset openedAt, DateTimeOffset? submittedAt) =>
        (submittedAt ?? openedAt).ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture);

    public static string FormatTimeTooltip(
        DateTimeOffset openedAt,
        DateTimeOffset? submittedAt,
        string? runLabel,
        string completedLabel = "Отправлен")
    {
        var opened = $"Открыт: {openedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture)}";
        var text = submittedAt is DateTimeOffset finished
            ? $"{opened}{Environment.NewLine}{completedLabel}: {finished.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture)}"
            : opened;
        return string.IsNullOrWhiteSpace(runLabel)
            ? text
            : $"{text}{Environment.NewLine}Группа: {runLabel}";
    }

    public static string FormatElapsed(int? elapsedMs)
    {
        if (elapsedMs is not int ms || ms < 0)
        {
            return "—";
        }

        var totalSeconds = Math.Max(0, (int)Math.Round(ms / 1000d, MidpointRounding.AwayFromZero));
        return $"{totalSeconds / 60}:{totalSeconds % 60:00}";
    }

    private static GridLength ProgressLength(bool hasProgress, int? current, int? total, bool isFill)
    {
        if (!hasProgress || current is not int value || total is not int max)
        {
            return new GridLength(isFill ? 0 : 1, GridUnitType.Star);
        }

        var clamped = Math.Min(value, max);
        return new GridLength(isFill ? clamped : Math.Max(max - clamped, 0.001), GridUnitType.Star);
    }
}
