using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizAttemptsPanelViewModel : ViewModelBase, IDisposable
{
    private readonly MainViewModel _shell;
    private readonly Func<QuizEditorViewModel?> _selectedEditor;
    private readonly CancellationTokenSource _lifetime = new();
    private Guid? _quizId;
    private bool _trackingEnabled;
    private bool _disposed;

    public QuizAttemptsPanelViewModel(MainViewModel shell, Func<QuizEditorViewModel?> selectedEditor)
    {
        _shell = shell;
        _selectedEditor = selectedEditor;
        _ = PollLoopAsync(_lifetime.Token);
    }

    public ObservableCollection<QuizAttemptRowViewModel> Attempts { get; } = [];

    [ObservableProperty]
    public partial string EmptyMessage { get; set; } = "Выберите тест.";

    [ObservableProperty]
    public partial bool HasAttempts { get; set; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _lifetime.Cancel();
        _lifetime.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task PollLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        try
        {
            await SyncFromEditorAsync(cancellationToken);
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await SyncFromEditorAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
    }

    private async Task SyncFromEditorAsync(CancellationToken cancellationToken)
    {
        var editor = _selectedEditor();
        var quizId = editor?.Id;
        if (quizId is null || editor is null)
        {
            if (_quizId is not null || _trackingEnabled)
            {
                _quizId = null;
                _trackingEnabled = false;
                Attempts.Clear();
                HasAttempts = false;
            }

            EmptyMessage = "Выберите тест.";
            return;
        }

        bool trackingEnabled;
        try
        {
            // Match student host/API: persisted quiz override + global prefs, not the unsaved editor draft.
            var taking = await _shell.UseAttemptServiceAsync(service =>
                service.GetTakingSettings(editor.Code, cancellationToken));
            trackingEnabled = taking.CollectStudentInfo;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (_quizId != quizId)
            {
                // Don't keep showing another quiz's rows while settings are unknown.
                _quizId = quizId;
                _trackingEnabled = false;
                Attempts.Clear();
                HasAttempts = false;
                EmptyMessage = FormatLoadError(ex);
                return;
            }

            trackingEnabled = _trackingEnabled;
        }

        if (quizId != _quizId || trackingEnabled != _trackingEnabled)
        {
            var quizChanged = quizId != _quizId;
            _quizId = quizId;
            _trackingEnabled = trackingEnabled;
            if (!trackingEnabled)
            {
                Attempts.Clear();
                HasAttempts = false;
                EmptyMessage =
                    "Сбор ФИО и результатов выключен. Включите в «Настройки» или задайте свои настройки у теста.";
                return;
            }

            // Drop previous quiz rows immediately so a failed refresh cannot leave them visible.
            if (quizChanged)
            {
                Attempts.Clear();
                HasAttempts = false;
            }

            EmptyMessage = "Пока нет попыток.";
        }

        if (_quizId is not Guid activeQuizId || !_trackingEnabled)
        {
            return;
        }

        try
        {
            var summaries = await _shell.UseAttemptServiceAsync(service =>
                service.ListByQuizId(activeQuizId, cancellationToken));
            // Editor may have changed while the list call was in flight.
            if (_quizId != activeQuizId)
            {
                return;
            }

            SyncAttempts(summaries);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Keep the last successful list for this quiz if the DB is briefly locked.
            if (!HasAttempts)
            {
                EmptyMessage = FormatLoadError(ex);
            }
        }
    }

    private void SyncAttempts(IReadOnlyList<QuizAttemptSummary> summaries)
    {
        var expanded = Attempts
            .Where(row => row.IsExpanded)
            .Select(row => row.Id)
            .ToHashSet();

        Attempts.Clear();
        foreach (var summary in summaries.OrderByDescending(item => item.OpenedAt))
        {
            var row = new QuizAttemptRowViewModel(summary);
            if (expanded.Contains(row.Id) && row.HasDetail)
            {
                row.IsExpanded = true;
            }

            Attempts.Add(row);
        }

        HasAttempts = Attempts.Count > 0;
        if (!HasAttempts)
        {
            EmptyMessage = "Пока нет попыток.";
        }
    }

    private static string FormatLoadError(Exception ex)
    {
        var detail = string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message.Trim();
        return $"Не удалось загрузить попытки: {detail}";
    }
}
