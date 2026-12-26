using System.Globalization;
using System.Text;

namespace StepInDev.Quiz.Desktop.ViewModels;

public static class LibraryItemFormatting
{
    /// <summary>
    /// Formats with the same offset basis as <see cref="LibraryDateBucketClassifier.Classify"/>
    /// (not <see cref="DateTimeOffset.ToLocalTime"/>), so DST near midnight cannot disagree
    /// with date-bucket membership.
    /// </summary>
    public static string FormatFullDateTime(DateTimeOffset value, TimeSpan? displayOffset = null) =>
        value.ToOffset(displayOffset ?? DateTimeOffset.Now.Offset)
            .ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);

    public static string FormatQuizToolTip(
        string displayTitle,
        DateTimeOffset? createdAt,
        DateTimeOffset updatedAt,
        DateTimeOffset? lastAttemptAt,
        string? folderName = null,
        TimeSpan? displayOffset = null)
    {
        var text = new StringBuilder(displayTitle);
        AppendFolder(text, folderName);
        if (lastAttemptAt is DateTimeOffset lastAt)
        {
            text.Append('\n').Append("Проведён: ").Append(FormatFullDateTime(lastAt, displayOffset));
        }

        AppendDates(text, createdAt, updatedAt, displayOffset);
        return text.ToString();
    }

    public static string FormatTypingToolTip(
        string displayTitle,
        string stats,
        DateTimeOffset? createdAt,
        DateTimeOffset updatedAt,
        string? folderName = null,
        TimeSpan? displayOffset = null,
        bool isReady = true)
    {
        var text = new StringBuilder(displayTitle);
        AppendFolder(text, folderName);
        text.Append('\n').Append(stats);
        if (!isReady)
        {
            text.Append('\n').Append("Не готов к прохождению");
        }

        AppendDates(text, createdAt, updatedAt, displayOffset);
        return text.ToString();
    }

    public static string FormatTypingToolTip(
        string displayTitle,
        string stats,
        DateTimeOffset? createdAt,
        DateTimeOffset updatedAt,
        DateTimeOffset? lastAttemptAt,
        string? folderName,
        TimeSpan? displayOffset)
    {
        var text = new StringBuilder(displayTitle);
        AppendFolder(text, folderName);
        text.Append('\n').Append(stats);
        if (lastAttemptAt is DateTimeOffset lastAt)
        {
            text.Append('\n').Append("Проведён: ").Append(FormatFullDateTime(lastAt, displayOffset));
        }

        AppendDates(text, createdAt, updatedAt, displayOffset);
        return text.ToString();
    }

    public static string FormatCrosswordToolTip(
        string displayTitle,
        DateTimeOffset? createdAt,
        DateTimeOffset updatedAt,
        string? folderName = null,
        TimeSpan? displayOffset = null)
    {
        var text = new StringBuilder(displayTitle);
        AppendFolder(text, folderName);
        AppendDates(text, createdAt, updatedAt, displayOffset);
        return text.ToString();
    }

    private static void AppendFolder(StringBuilder text, string? folderName)
    {
        if (!string.IsNullOrWhiteSpace(folderName))
        {
            text.Append('\n').Append("Папка: ").Append(folderName);
        }
    }

    private static void AppendDates(
        StringBuilder text,
        DateTimeOffset? createdAt,
        DateTimeOffset updatedAt,
        TimeSpan? displayOffset)
    {
        text.Append('\n').Append("Изменён: ").Append(FormatFullDateTime(updatedAt, displayOffset));
        if (createdAt is DateTimeOffset created)
        {
            text.Append('\n').Append("Создан: ").Append(FormatFullDateTime(created, displayOffset));
        }
    }
}
