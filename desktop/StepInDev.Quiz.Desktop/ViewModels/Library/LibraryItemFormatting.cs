using System.Globalization;
using System.Text;

namespace StepInDev.Quiz.Desktop.ViewModels;

public static class LibraryItemFormatting
{
    public static string FormatFullDateTime(DateTimeOffset value) =>
        value.ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);

    public static string FormatQuizToolTip(
        string displayTitle,
        DateTimeOffset? createdAt,
        DateTimeOffset updatedAt,
        DateTimeOffset? lastAttemptAt,
        string? folderName = null)
    {
        var text = new StringBuilder(displayTitle);
        AppendFolder(text, folderName);
        if (lastAttemptAt is DateTimeOffset lastAt)
        {
            text.Append('\n').Append("Проведён: ").Append(FormatFullDateTime(lastAt));
        }

        AppendDates(text, createdAt, updatedAt);
        return text.ToString();
    }

    public static string FormatCrosswordToolTip(
        string displayTitle,
        DateTimeOffset? createdAt,
        DateTimeOffset updatedAt,
        string? folderName = null)
    {
        var text = new StringBuilder(displayTitle);
        AppendFolder(text, folderName);
        AppendDates(text, createdAt, updatedAt);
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
        DateTimeOffset updatedAt)
    {
        text.Append('\n').Append("Изменён: ").Append(FormatFullDateTime(updatedAt));
        if (createdAt is DateTimeOffset created)
        {
            text.Append('\n').Append("Создан: ").Append(FormatFullDateTime(created));
        }
    }
}
