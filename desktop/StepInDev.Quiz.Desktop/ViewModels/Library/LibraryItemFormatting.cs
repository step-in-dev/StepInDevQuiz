using System.Globalization;
using System.Text;

namespace StepInDev.Quiz.Desktop.ViewModels;

public readonly record struct TypingToolTipInfo(
    string DisplayTitle,
    string Stats,
    DateTimeOffset? CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? LastAttemptAt = null,
    string? FolderName = null,
    TimeSpan? DisplayOffset = null,
    bool IsReady = true);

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

    public static string FormatDate(DateTimeOffset value, TimeSpan? displayOffset = null) =>
        value.ToOffset(displayOffset ?? DateTimeOffset.Now.Offset)
            .ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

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

    public static string FormatTypingToolTip(TypingToolTipInfo info)
    {
        var text = new StringBuilder(info.DisplayTitle);
        AppendFolder(text, info.FolderName);
        text.Append('\n').Append(info.Stats);
        if (!info.IsReady)
        {
            text.Append('\n').Append("Не готов к прохождению");
        }

        if (info.LastAttemptAt is DateTimeOffset lastAt)
        {
            text.Append('\n').Append("Проведён: ").Append(FormatFullDateTime(lastAt, info.DisplayOffset));
        }

        AppendDates(text, info.CreatedAt, info.UpdatedAt, info.DisplayOffset);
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
