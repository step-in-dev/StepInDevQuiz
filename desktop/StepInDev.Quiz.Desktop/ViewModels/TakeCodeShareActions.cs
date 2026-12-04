namespace StepInDev.Quiz.Desktop.ViewModels;

internal static class TakeCodeShareActions
{
    public static bool TryBuildTakeUrl(
        string? selectedUrl,
        string? code,
        string missingUrlMessage,
        Action<string> notifyWarning,
        out string url)
    {
        url = string.Empty;
        if (string.IsNullOrWhiteSpace(selectedUrl))
        {
            notifyWarning(missingUrlMessage);
            return false;
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        url = $"{selectedUrl.TrimEnd('/')}/take/{code}";
        return true;
    }

    public static async Task CopyTextAsync(
        string? text,
        Func<string, Task<bool>>? copy = null,
        Action<string>? notifySuccess = null,
        string? successMessage = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var copyText = copy ?? ShellDialogs.CopyTextToClipboardAsync;
        if (!await copyText(text))
        {
            return;
        }

        if (notifySuccess is not null && !string.IsNullOrEmpty(successMessage))
        {
            notifySuccess(successMessage);
        }
    }

    public static Task CopyTakeUrlAsync(
        string? selectedUrl,
        string? code,
        string missingUrlMessage,
        Action<string> notifyWarning,
        Action<string> notifySuccess,
        Func<string, Task<bool>>? copy = null)
    {
        if (!TryBuildTakeUrl(selectedUrl, code, missingUrlMessage, notifyWarning, out var url))
        {
            return Task.CompletedTask;
        }

        return CopyTextAsync(url, copy, notifySuccess, "Адрес скопирован");
    }

    public static async Task OpenTakeUrlAsync(
        string? selectedUrl,
        string? code,
        string missingUrlMessage,
        Action<string> notifyWarning,
        Action<string> notifyError,
        Func<string, Task>? open = null)
    {
        if (!TryBuildTakeUrl(selectedUrl, code, missingUrlMessage, notifyWarning, out var url))
        {
            return;
        }

        try
        {
            var openUri = open ?? ShellDialogs.OpenUriAsync;
            await openUri(url);
        }
        catch (Exception ex)
        {
            notifyError(ex.Message);
        }
    }
}
