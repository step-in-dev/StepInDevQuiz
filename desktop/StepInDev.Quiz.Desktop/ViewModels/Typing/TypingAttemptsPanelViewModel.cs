using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class TypingAttemptsPanelViewModel : ViewModelBase, IDisposable
{
    internal const string CollectionDisabledEmptyMessage =
        QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage;

    private readonly MainViewModel _shell;
    private readonly Func<TypingTextEditorViewModel?> _selectedEditor;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly object _gate = new();
    private Guid? _textId;
    private bool _trackingEnabled;
    private int _syncGeneration;
    private bool _disposed;

    public TypingAttemptsPanelViewModel(MainViewModel shell, Func<TypingTextEditorViewModel?> selectedEditor)
    {
        _shell = shell;
        _selectedEditor = selectedEditor;
        WireRunsController();
        _ = PollLoopAsync(_lifetime.Token);
    }

    public QuizRunsController RunsController { get; } = new();

    public ObservableCollection<TypingAttemptRowViewModel> Attempts { get; } = [];

    internal Func<string, string, Task<bool>> ConfirmAsync { get; set; } = ShellDialogs.ConfirmAsync;

    internal Func<string, string, string, string, int, bool, Task<string?>> PromptRunNameAsync { get; set; } =
        (title, message, initial, placeholder, maxLength, allowEmpty) =>
            ShellDialogs.PromptTextAsync(title, message, initial, placeholder, maxLength, allowEmpty);

    [ObservableProperty]
    public partial double NameColumnWidth { get; set; } = UiPreferences.DefaultAttemptsNameColumnWidth;

    [ObservableProperty]
    public partial string EmptyMessage { get; set; } = "Выберите текст.";

    [ObservableProperty]
    public partial string SummaryText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ClearAttemptsCommand))]
    [NotifyPropertyChangedFor(nameof(ShowToolbar), nameof(ShowEmptyMessage), nameof(ShowOverflow))]
    public partial bool HasAttempts { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowToolbar))]
    public partial bool ShowResultsChrome { get; set; }

    public bool ShowToolbar => ShowResultsChrome || HasAttempts;

    public bool ShowEmptyMessage => !HasAttempts;

    public bool ShowOverflow => HasAttempts && RunsController.ShowClearAllAttempts;

    internal int TotalResultsCount => Math.Max(RunsController.TotalAttemptCount, Attempts.Count);

    public string TabHeader =>
        TotalResultsCount > 0 ? $"Результаты ({TotalResultsCount})" : "Результаты";

    public void NotifySelectedEditorChanged()
    {
        var editor = _selectedEditor();
        var textId = editor is { IsCustom: true } custom ? custom.Id : (Guid?)null;
        lock (_gate)
        {
            if (textId != _textId)
            {
                Interlocked.Increment(ref _syncGeneration);
                _textId = textId;
                _trackingEnabled = false;
                ClearAttemptsUnlocked(textId is null ? "Выберите текст." : EmptyMessage);
                ShowResultsChrome = false;
            }
        }

        _ = SyncFromEditorAsync(_lifetime.Token);
    }

    public void RefreshNow() => _ = SyncFromEditorAsync(_lifetime.Token);

    [RelayCommand]
    private async Task RenameAttemptAsync(TypingAttemptRowViewModel? row)
    {
        if (row is null || _disposed)
        {
            return;
        }

        var name = await PromptRunNameAsync(
            "Переименовать ученика",
            "Фамилия и имя:",
            row.FullName,
            "Иванов Иван",
            QuizAttemptLimits.FullNameMaxLength,
            false);
        if (string.IsNullOrWhiteSpace(name) || _disposed)
        {
            return;
        }

        var trimmed = name.Trim();
        if (string.Equals(trimmed, row.FullName, StringComparison.Ordinal))
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            await _shell.Services.For<ITypingAttemptService>().UseAsync(service =>
                service.RenameAttempt(row.Id, trimmed, cancellationToken));
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось переименовать результат: {FormatExceptionDetail(ex)}");
    }

    [RelayCommand]
    private async Task DeleteAttemptAsync(TypingAttemptRowViewModel? row)
    {
        if (row is null || _disposed)
        {
            return;
        }

        var confirmed = await ConfirmAsync(
            "Удалить результат",
            $"Удалить результат «{row.FullName}»?");
        if (!confirmed || _disposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            await _shell.Services.For<ITypingAttemptService>().UseAsync(service =>
                service.DeleteAttempt(row.Id, cancellationToken));
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось удалить результат: {FormatExceptionDetail(ex)}");
    }

    [RelayCommand(CanExecute = nameof(CanClearAttempts))]
    private async Task ClearAttemptsAsync()
    {
        Guid textId;
        int count;
        lock (_gate)
        {
            if (_disposed || !_textId.HasValue || Attempts.Count == 0)
            {
                return;
            }

            textId = _textId.Value;
            count = TotalResultsCount;
        }

        var confirmed = await ConfirmAsync(
            "Очистить результаты",
            $"Удалить все результаты по этому тексту ({count})?");
        if (!confirmed || _disposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            await _shell.Services.For<ITypingAttemptService>().UseAsync(service =>
                service.DeleteByTextId(textId, cancellationToken));
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось очистить результаты: {FormatExceptionDetail(ex)}");
    }

    private bool CanClearAttempts() => HasAttempts;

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

    private void SyncAttempts(
        IReadOnlyList<TypingAttemptSummary> summaries,
        int generation,
        Guid expectedTextId)
    {
        lock (_gate)
        {
            if (IsStale(generation) || _textId != expectedTextId)
            {
                return;
            }

            var ordered = OrderSummariesForDisplay(summaries);
            var existingById = new Dictionary<Guid, TypingAttemptRowViewModel>();
            foreach (var row in Attempts)
            {
                existingById[row.Id] = row;
            }

            var next = new List<TypingAttemptRowViewModel>(ordered.Count);
            foreach (var summary in ordered)
            {
                if (existingById.TryGetValue(summary.Id, out var existing)
                    && (existing.Matches(summary) || existing.TryApplyOpenedProgress(summary)))
                {
                    next.Add(existing);
                    continue;
                }

                next.Add(new TypingAttemptRowViewModel(summary));
            }

            if (AttemptRowListReconciler.ApplyDiff(Attempts, next))
            {
                HasAttempts = Attempts.Count > 0;
                NotifyTabHeaderChanged();
            }

            if (!HasAttempts)
            {
                EmptyMessage = EmptyMessageForCurrentSelection();
            }

            SummaryText = FormatSummaryText();
            ApplyRowRunState();
        }
    }

    private string FormatSummaryText()
    {
        if (Attempts.Count == 0)
        {
            return string.Empty;
        }

        var submitted = Attempts.Where(row => row.IsSubmitted).ToList();
        if (submitted.Count == 0)
        {
            return $"Завершили: 0 из {Attempts.Count}";
        }

        var avgCpm = (int)Math.Round(
            submitted.Where(row => row.Cpm.HasValue).Average(row => row.Cpm!.Value),
            MidpointRounding.AwayFromZero);
        var avgAcc = Math.Round(
            submitted.Where(row => row.Accuracy.HasValue).Average(row => row.Accuracy!.Value),
            1,
            MidpointRounding.AwayFromZero);
        return string.Create(
            CultureInfo.CurrentCulture,
            $"Завершили: {submitted.Count} из {Attempts.Count} · Средняя: {avgCpm} зн/мин · {avgAcc:0.#}%");
    }

    private void ClearAttemptsUnlocked(string emptyMessage)
    {
        Selection.Clear(Attempts);
        RunsController.Reset();
        Attempts.Clear();
        HasAttempts = false;
        SummaryText = string.Empty;
        NotifyTabHeaderChanged();
        EmptyMessage = emptyMessage;
    }

    private bool IsStale(int generation) =>
        generation != _syncGeneration || _lifetime.IsCancellationRequested;

    private void NotifyTabHeaderChanged() => OnPropertyChanged(nameof(TabHeader));

    internal async Task RunWithErrorToastAsync(
        Func<CancellationToken, Task> action,
        Func<Exception, string> formatError)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await action(_lifetime.Token);
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            if (!_disposed)
            {
                _shell.Notifier.Show(formatError(ex), NotificationType.Error);
            }
        }
    }

    private static string FormatLoadError(Exception ex) =>
        $"Не удалось загрузить попытки: {FormatExceptionDetail(ex)}";

    private static string FormatExceptionDetail(Exception ex) =>
        string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message.Trim();

    partial void OnNameColumnWidthChanged(double value)
    {
        if (_disposed)
        {
            return;
        }

        _shell.HandleAttemptsNameColumnWidthChanged(value, normalized => NameColumnWidth = normalized);
    }
}
