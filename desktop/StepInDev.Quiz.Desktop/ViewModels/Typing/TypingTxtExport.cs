using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal static class TypingTxtExport
{
    public static async Task<string> ReadAsync(string path)
    {
        var info = new FileInfo(path);
        if (info.Length > TypingLimits.MaxTextFileBytes)
        {
            throw new InvalidTypingTextException("Файл не должен превышать 256 КБ.");
        }

        return await File.ReadAllTextAsync(path);
    }

    public static async Task SaveAsync(
        string title,
        string body,
        Func<string, Task<string?>>? pickSavePathAsync,
        Action<string> notifySuccess)
    {
        var suggested = LibrarySelection.SanitizeFileName(TypingText.DisplayTitle(title), "текст") + ".txt";
        var path = pickSavePathAsync is not null
            ? await pickSavePathAsync(suggested)
            : await ShellDialogs.PickSaveTxtPathAsync(suggested);
        if (path is null)
        {
            return;
        }

        await File.WriteAllTextAsync(path, body ?? string.Empty);
        notifySuccess("Текст сохранён");
    }
}
