using System.Diagnostics;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizAttemptsPanelViewModel
{
    /// <summary>
    /// Test seam for text prompt dialogs (defaults to <see cref="ShellDialogs.PromptTextAsync"/>).
    /// </summary>
    internal Func<string, string, string, string, int, Task<string?>> PromptTextAsync { get; set; } =
        (title, message, initial, placeholder, maxLength) =>
            ShellDialogs.PromptTextAsync(title, message, initial, placeholder, maxLength);

    [RelayCommand]
    private async Task RenameAttemptAsync(QuizAttemptRowViewModel? row)
    {
        if (row is null || _disposed)
        {
            return;
        }

        var nextName = await PromptTextAsync(
            "Переименовать ученика",
            "ФИО",
            row.FullName,
            "Фамилия Имя",
            QuizAttemptLimits.FullNameMaxLength);
        if (nextName is null || _disposed)
        {
            return;
        }

        var trimmed = nextName.Trim();
        if (trimmed.Length == 0 || string.Equals(trimmed, row.FullName, StringComparison.Ordinal))
        {
            return;
        }

        try
        {
            await _shell.Services.For<IQuizAttemptService>().UseAsync(service =>
                service.RenameAttempt(row.Id, trimmed, _lifetime.Token));
            await SyncFromEditorAsync(_lifetime.Token);
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            _shell.Notifier.Show(
                $"Не удалось переименовать: {FormatExceptionDetail(ex)}",
                NotificationType.Error);
        }
    }
}
