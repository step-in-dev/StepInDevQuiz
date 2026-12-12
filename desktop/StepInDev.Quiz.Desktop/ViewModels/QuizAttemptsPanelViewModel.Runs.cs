using System.Diagnostics;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizAttemptsPanelViewModel
{
    /// <summary>
    /// Test seam for run-name prompt dialogs (defaults to <see cref="ShellDialogs.PromptTextAsync"/>).
    /// </summary>
    internal Func<string, string, string, string, int, bool, Task<string?>> PromptRunNameAsync { get; set; } =
        (title, message, initial, placeholder, maxLength, allowEmpty) =>
            ShellDialogs.PromptTextAsync(title, message, initial, placeholder, maxLength, allowEmpty);

    public bool ShowOverflow => HasAttempts || RunsController.HasRuns;

    internal void WireRunsController()
    {
        RunsController.AttachCommands(SelectRunCommand, StartNewRunCommand);
        RunsController.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(QuizRunsController.RunCount)
                or nameof(QuizRunsController.HasRuns))
            {
                OnPropertyChanged(nameof(ShowOverflow));
            }
        };
    }

    partial void OnHasAttemptsChanged(bool value) => OnPropertyChanged(nameof(ShowOverflow));

    [RelayCommand]
    private void SelectRun(QuizRunMenuItemViewModel? item)
    {
        if (item is null || _disposed)
        {
            return;
        }

        RunsController.Select(item.RunId);
        RefreshNow();
    }

    [RelayCommand]
    private async Task StartNewRunAsync()
    {
        var quizId = CurrentQuizId;
        if (quizId is null || _disposed)
        {
            return;
        }

        var name = await PromptRunNameAsync(
            "Новое проведение",
            "Название (необязательно):",
            string.Empty,
            "Например, 8А (1 гр.)",
            QuizRun.NameMaxLength,
            true);
        if (name is null || _disposed)
        {
            return;
        }

        try
        {
            var created = await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.StartNewRun(quizId.Value, name.Trim(), _lifetime.Token));
            RunsController.Select(created.Id);
            RefreshNow();
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            _shell.Notifier.Show(
                $"Не удалось начать проведение: {FormatExceptionDetail(ex)}",
                NotificationType.Error);
        }
    }

    [RelayCommand]
    private async Task RenameRunAsync()
    {
        var run = RunsController.SelectedRun;
        if (run is null || _disposed)
        {
            return;
        }

        var name = await PromptRunNameAsync(
            "Переименовать проведение",
            "Название (можно оставить пустым):",
            run.Name,
            "Например, 8А (1 гр.)",
            QuizRun.NameMaxLength,
            true);
        if (name is null || _disposed)
        {
            return;
        }

        try
        {
            await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.RenameRun(run.Id, name.Trim(), _lifetime.Token));
            RefreshNow();
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            _shell.Notifier.Show(
                $"Не удалось переименовать проведение: {FormatExceptionDetail(ex)}",
                NotificationType.Error);
        }
    }

    [RelayCommand]
    private async Task DeleteRunAsync()
    {
        var run = RunsController.SelectedRun;
        if (run is null || _disposed)
        {
            return;
        }

        var confirmed = await ConfirmAsync(
            "Удалить проведение",
            $"Удалить проведение «{QuizRunsController.FormatLabel(run)}» и все его результаты ({run.AttemptCount})?");
        if (!confirmed || _disposed)
        {
            return;
        }

        try
        {
            await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.DeleteRun(run.Id, _lifetime.Token));
            RefreshNow();
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            _shell.Notifier.Show(
                $"Не удалось удалить проведение: {FormatExceptionDetail(ex)}",
                NotificationType.Error);
        }
    }

    [RelayCommand]
    private async Task MoveAttemptAsync(MoveAttemptToRunRequest? request)
    {
        if (request is null || _disposed)
        {
            return;
        }

        try
        {
            await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.MoveAttempt(request.AttemptId, request.TargetRunId, _lifetime.Token));
            RefreshNow();
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            _shell.Notifier.Show(
                $"Не удалось перенести результат: {FormatExceptionDetail(ex)}",
                NotificationType.Error);
        }
    }

    [RelayCommand]
    private async Task SplitAttemptAsync(QuizAttemptRowViewModel? row)
    {
        if (row is null || _disposed || !CanSplitRow(row))
        {
            return;
        }

        var movedCount = CountAttemptsFrom(row);
        var name = await PromptRunNameAsync(
            "Отделить в новое проведение",
            $"Перенести {movedCount} {AttemptsWord(movedCount)} (от «{row.FullName}» и новее) в новое проведение. Название (необязательно):",
            string.Empty,
            "Например, 8А (2 гр.)",
            QuizRun.NameMaxLength,
            true);
        if (name is null || _disposed)
        {
            return;
        }

        try
        {
            var result = await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.SplitFromAttempt(row.Id, name.Trim(), _lifetime.Token));
            RunsController.Select(result.NewRun.Id);
            RefreshNow();
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            _shell.Notifier.Show(
                $"Не удалось отделить результат: {FormatExceptionDetail(ex)}",
                NotificationType.Error);
        }
    }

    internal bool CanSplitRow(QuizAttemptRowViewModel row)
    {
        if (row.RunId == Guid.Empty)
        {
            return false;
        }

        var moved = CountAttemptsFrom(row);
        var totalInRun = Attempts.Count(item => item.RunId == row.RunId);
        return moved >= 1 && moved < totalInRun;
    }

    internal int CountAttemptsFrom(QuizAttemptRowViewModel row) =>
        Attempts.Count(item => item.RunId == row.RunId && item.OpenedAt >= row.OpenedAt);

    internal void ApplyRowRunActions()
    {
        foreach (var row in Attempts)
        {
            row.CanSplit = CanSplitRow(row);
            row.RunLabel = RunsController.IsAllRunsSelected
                ? RunsController.LabelFor(row.RunId)
                : null;
        }
    }

    private Guid? CurrentQuizId
    {
        get
        {
            lock (_gate)
            {
                return _disposed ? null : _quizId;
            }
        }
    }

    private static string AttemptsWord(int count)
    {
        var mod10 = count % 10;
        var mod100 = count % 100;
        if (mod10 == 1 && mod100 != 11)
        {
            return "попытку";
        }

        return mod10 is >= 2 and <= 4 && mod100 is < 12 or > 14
            ? "попытки"
            : "попыток";
    }
}
