using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public abstract partial class AttemptsPanelViewModelBase<TEditor, TRow>
    : ViewModelBase, IAttemptsPanelHost, IDisposable
    where TEditor : class
    where TRow : class, IAttemptRowItem
{
    private readonly string _emptyOwnerMessage;
    private int _syncGeneration;

    protected AttemptsPanelViewModelBase(
        MainViewModel shell,
        Func<TEditor?> selectedEditor,
        string emptyOwnerMessage)
    {
        Shell = shell;
        SelectedEditor = selectedEditor;
        _emptyOwnerMessage = emptyOwnerMessage;
        EmptyMessage = emptyOwnerMessage;
        LifetimeToken = Lifetime.Token;
        WireRunsController();
    }

    protected MainViewModel Shell { get; }

    protected Func<TEditor?> SelectedEditor { get; }

    protected CancellationTokenSource Lifetime { get; } = new();

    protected CancellationToken LifetimeToken { get; }

    protected object Gate { get; } = new();

    protected Guid? OwnerId { get; set; }

    protected bool TrackingEnabled { get; set; }

    protected bool HasLoadedTracking { get; set; }

    protected bool IsDisposed { get; private set; }

    public QuizRunsController RunsController { get; } = new();

    public QuizAttemptSelectionController Selection { get; } = new();

    public ObservableCollection<TRow> Attempts { get; } = [];

    /// <summary>
    /// Incremented after each successful <see cref="SyncAttempts"/> pass (including no-op reuse).
    /// </summary>
    internal int AttemptSyncCount { get; private set; }

    /// <summary>
    /// Test seam for confirmation dialogs (defaults to <see cref="ShellDialogs.ConfirmAsync"/>).
    /// </summary>
    internal Func<string, string, Task<bool>> ConfirmAsync { get; set; } = ShellDialogs.ConfirmAsync;

    /// <summary>
    /// Test seam for text prompt dialogs (defaults to <see cref="ShellDialogs.PromptTextAsync"/>).
    /// </summary>
    internal Func<string, string, string, string, int, Task<string?>> PromptTextAsync { get; set; } =
        (title, message, initial, placeholder, maxLength) =>
            ShellDialogs.PromptTextAsync(title, message, initial, placeholder, maxLength);

    /// <summary>
    /// Test seam for run-name prompt dialogs (defaults to <see cref="ShellDialogs.PromptTextAsync"/>).
    /// </summary>
    internal Func<string, string, string, string, int, bool, Task<string?>> PromptRunNameAsync { get; set; } =
        (title, message, initial, placeholder, maxLength, allowEmpty) =>
            ShellDialogs.PromptTextAsync(title, message, initial, placeholder, maxLength, allowEmpty);

    [ObservableProperty]
    public partial double NameColumnWidth { get; set; } = UiPreferences.DefaultAttemptsNameColumnWidth;

    [ObservableProperty]
    public partial string EmptyMessage { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ClearAttemptsCommand))]
    [NotifyPropertyChangedFor(
        nameof(ShowToolbar),
        nameof(ShowEmptyMessage),
        nameof(ShowOverflow),
        nameof(ShowSelectionBar))]
    public partial bool HasAttempts { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowToolbar))]
    public partial bool ShowResultsChrome { get; set; }

    public bool ShowToolbar => ShowResultsChrome || HasAttempts;

    public virtual bool ShowEmptyMessage => !HasAttempts;

    public virtual bool ShowSelectionBar => HasAttempts && Selection.HasSelection;

    public bool ShowOverflow => HasAttempts && RunsController.ShowClearAllAttempts;

    internal int TotalResultsCount => Math.Max(RunsController.TotalAttemptCount, Attempts.Count);

    public string TabHeader =>
        TotalResultsCount > 0 ? $"Результаты ({TotalResultsCount})" : "Результаты";

    protected void StartPolling() => _ = PollLoopAsync(LifetimeToken);

    /// <summary>
    /// Drop stale rows immediately when the selected editor changes, then refresh
    /// without waiting for the next poll tick.
    /// </summary>
    public void NotifySelectedEditorChanged()
    {
        var editor = SelectedEditor();
        var ownerId = ResolveOwnerId(editor);
        lock (Gate)
        {
            if (ownerId != OwnerId)
            {
                // Invalidate in-flight syncs before mutating shared state.
                Interlocked.Increment(ref _syncGeneration);
                OwnerId = ownerId;
                TrackingEnabled = false;
                HasLoadedTracking = false;
                // Keep the current empty text until sync knows tracking; do not claim "no attempts".
                ClearAttemptsUnlocked(ownerId is null ? _emptyOwnerMessage : EmptyMessage);
                ShowResultsChrome = false;
                OnOwnerSwitchedUnlocked(ownerId);
            }
        }

        OnAfterEditorChanged();
        TriggerSync();
    }

    /// <summary>
    /// Re-read taking settings and attempts for the current owner without waiting for the poll tick.
    /// </summary>
    public void RefreshNow() => TriggerSync();

    private void TriggerSync()
    {
        if (IsDisposed)
        {
            return;
        }

        _ = SyncSafelyAsync(LifetimeToken);
    }

    private async Task SyncSafelyAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SyncFromEditorAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
    }

    [RelayCommand]
    private async Task RenameAttemptAsync(IAttemptRowItem? row)
    {
        if (row is null || IsDisposed)
        {
            return;
        }

        var nextName = await PromptTextAsync(
            "Переименовать ученика",
            "ФИО",
            row.FullName,
            "Фамилия Имя",
            QuizAttemptLimits.FullNameMaxLength);
        if (nextName is null || IsDisposed)
        {
            return;
        }

        var trimmed = nextName.Trim();
        if (trimmed.Length == 0 || string.Equals(trimmed, row.FullName, StringComparison.Ordinal))
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            await RenameAttemptServiceAsync(row.Id, trimmed, cancellationToken);
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось переименовать: {FormatExceptionDetail(ex)}");
    }

    [RelayCommand]
    private async Task DeleteAttemptAsync(IAttemptRowItem? row)
    {
        if (row is null || IsDisposed)
        {
            return;
        }

        var confirmed = await ConfirmAsync(
            "Удалить результат",
            $"Удалить результат «{row.FullName}»?");
        if (!confirmed || IsDisposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            await DeleteAttemptServiceAsync(row.Id, cancellationToken);
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось удалить результат: {FormatExceptionDetail(ex)}");
    }

    [RelayCommand(CanExecute = nameof(CanClearAttempts))]
    private async Task ClearAttemptsAsync()
    {
        Guid ownerId;
        int count;
        lock (Gate)
        {
            if (IsDisposed || !OwnerId.HasValue || Attempts.Count == 0)
            {
                return;
            }

            ownerId = OwnerId.Value;
            count = TotalResultsCount;
        }

        var confirmed = await ConfirmAsync(
            "Очистить результаты",
            FormatClearAttemptsConfirmMessage(count));
        if (!confirmed || IsDisposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            await DeleteAllAttemptsServiceAsync(ownerId, cancellationToken);
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось очистить результаты: {FormatExceptionDetail(ex)}");
    }

    private bool CanClearAttempts() => HasAttempts;

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!disposing || IsDisposed)
        {
            return;
        }

        IsDisposed = true;
        Lifetime.Cancel();
        OnDisposing();
        Lifetime.Dispose();
    }

    internal async Task RunWithErrorToastAsync(
        Func<CancellationToken, Task> action,
        Func<Exception, string> formatError)
    {
        if (IsDisposed)
        {
            return;
        }

        try
        {
            await action(LifetimeToken);
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            if (!IsDisposed)
            {
                Shell.Notifier.Show(formatError(ex), NotificationType.Error);
            }
        }
    }

    private bool _clearingAttempts;

    protected void ClearAttemptsUnlocked(string emptyMessage)
    {
        _clearingAttempts = true;
        try
        {
            Selection.Clear(Attempts);
            RunsController.Reset();
            Attempts.Clear();
            HasAttempts = false;
            OnAttemptsClearedUnlocked();
            NotifyTabHeaderChanged();
            EmptyMessage = emptyMessage;
        }
        finally
        {
            _clearingAttempts = false;
        }
    }

    protected void NotifyTabHeaderChanged() => OnPropertyChanged(nameof(TabHeader));

    protected static string FormatLoadError(Exception ex) => AttemptPanelRunStateHelper.FormatLoadError(ex);

    protected static string FormatExceptionDetail(Exception ex) => AttemptPanelRunStateHelper.FormatExceptionDetail(ex);

    protected abstract string FormatClearAttemptsConfirmMessage(int count);

    protected virtual void OnOwnerSwitchedUnlocked(Guid? ownerId)
    {
    }

    protected virtual void OnAfterEditorChanged()
    {
    }

    protected virtual void OnAttemptsClearedUnlocked()
    {
    }

    protected virtual void OnHasAttemptsChangedCore(bool value)
    {
    }

    protected virtual void OnShowResultsChromeChangedCore(bool value)
    {
    }

    protected virtual void OnDisposing()
    {
    }

    partial void OnNameColumnWidthChanged(double value)
    {
        if (!IsDisposed)
        {
            Shell.HandleAttemptsNameColumnWidthChanged(value, normalized => NameColumnWidth = normalized);
        }
    }

    partial void OnHasAttemptsChanged(bool value) => OnHasAttemptsChangedCore(value);

    partial void OnShowResultsChromeChanged(bool value) => OnShowResultsChromeChangedCore(value);
}
