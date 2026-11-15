using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Desktop;
using QuestionShuffleMode = StepInDev.Quiz.Domain.Quizzes.QuestionShuffle;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class QuizEditorViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;
    private readonly QuizWorkspaceViewModel _workspace;

    internal MainViewModel Shell => _shell;
    private readonly QuizEditHistory _history;
    private readonly Guid _id;
    private readonly DateTimeOffset _createdAt;
    private readonly DebounceGate _saveGate = new();
    private readonly DebounceGate _historyGate = new();
    private readonly DebounceGate _savedFadeGate = new();
    private readonly DebounceGate _movedFlashGate = new();
    private DateTimeOffset _updatedAt;
    private bool _suppressEditNotifications;
    private bool _saveFailureNotified;
    private int _editVersion;
    private decimal _committedTimeLimitMinutes = QuizLimits.DefaultTimeLimitMinutes;

    public QuizEditorViewModel(MainViewModel shell, QuizWorkspaceViewModel workspace, QuizContent content)
    {
        _shell = shell;
        _workspace = workspace;
        _id = content.Id;
        _createdAt = content.CreatedAt;
        _updatedAt = content.UpdatedAt;
        _suppressEditNotifications = true;
        Title = content.Title;
        Code = content.Code;
        Mode = content.Mode;
        TimeLimitMinutes = content.TimeLimitMinutes;
        _committedTimeLimitMinutes = TimeLimitMinutes ?? QuizLimits.DefaultTimeLimitMinutes;
        MarkScaleId = content.MarkScaleId;
        QuestionShuffle = content.QuestionShuffle;
        RebuildMarkScaleMenuItems();

        Questions.CollectionChanged += OnQuestionsCollectionChanged;
        _workspace.PropertyChanged += OnWorkspacePropertyChanged;

        foreach (var question in content.Questions)
        {
            Questions.Add(QuestionEditorViewModel.FromContent(this, question));
        }

        RefreshDisplayNumbers();
        RefreshReadiness();
        _history = _workspace.GetOrCreateEditHistory(ToContent());
        _suppressEditNotifications = false;
        RefreshHistoryCommands();
    }

    public Guid Id => _id;

    public bool IsDirty { get; private set; }

    public QuizAttemptsPanelViewModel AttemptsPanel => _workspace.AttemptsPanel;

    public bool IsQuestionsTabSelected => !_workspace.IsResultsTabSelected;

    public bool IsResultsTabSelected => _workspace.IsResultsTabSelected;

    public string QuestionsTabHeader =>
        Questions.Count > 0 ? $"Вопросы ({Questions.Count})" : "Вопросы";

    public string PasteTooltip =>
        _workspace.HasCopiedQuestion
            ? $"Вставить: {_workspace.CopiedQuestionPreview}"
            : "Вставить вопрос";

    [ObservableProperty]
    public partial string Title { get; set; }

    [ObservableProperty]
    public partial string Code { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPracticeMode))]
    [NotifyPropertyChangedFor(nameof(IsControlMode))]
    [NotifyPropertyChangedFor(nameof(ModeText))]
    [NotifyPropertyChangedFor(nameof(TimeLimitText))]
    [NotifyPropertyChangedFor(nameof(TimeLimitTooltip))]
    [NotifyPropertyChangedFor(nameof(MarkScaleText))]
    [NotifyPropertyChangedFor(nameof(MarkScaleTooltip))]
    [NotifyPropertyChangedFor(nameof(IsNoMarkScale))]
    public partial QuizMode Mode { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TimeLimitText))]
    [NotifyPropertyChangedFor(nameof(TimeLimitTooltip))]
    public partial decimal? TimeLimitMinutes { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MarkScaleText))]
    [NotifyPropertyChangedFor(nameof(MarkScaleTooltip))]
    [NotifyPropertyChangedFor(nameof(IsNoMarkScale))]
    public partial Guid? MarkScaleId { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(QuestionShuffleText))]
    [NotifyPropertyChangedFor(nameof(IsQuestionShuffleNone))]
    [NotifyPropertyChangedFor(nameof(IsQuestionShuffleByPoints))]
    [NotifyPropertyChangedFor(nameof(IsQuestionShuffleAll))]
    public partial QuestionShuffleMode QuestionShuffle { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReady))]
    [NotifyPropertyChangedFor(nameof(HasReadinessIssues))]
    public partial IReadOnlyList<QuizIssue> ReadinessIssues { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSaving))]
    [NotifyPropertyChangedFor(nameof(IsSaved))]
    [NotifyPropertyChangedFor(nameof(IsSaveFailed))]
    [NotifyPropertyChangedFor(nameof(IsSaveStatusHidden))]
    [NotifyPropertyChangedFor(nameof(SaveStatusText))]
    public partial SaveState SaveState { get; set; } = SaveState.Idle;

    [ObservableProperty]
    public partial string SaveError { get; set; } = string.Empty;

    public bool IsReady => ReadinessIssues.Count == 0;

    public bool HasReadinessIssues => ReadinessIssues.Count > 0;

    public bool IsSaving => SaveState == SaveState.Saving;

    public bool IsSaved => SaveState == SaveState.Saved;

    public bool IsSaveFailed => SaveState == SaveState.Failed;

    public bool IsSaveStatusHidden => SaveState == SaveState.Idle;

    public string SaveStatusText => SaveState switch
    {
        SaveState.Saving => "Сохранение…",
        SaveState.Saved => "Сохранено",
        SaveState.Failed => "Не сохранено",
        _ => string.Empty
    };

    public bool IsPracticeMode => Mode == QuizMode.Practice;

    public bool IsControlMode => Mode == QuizMode.Control;

    public string ModeText => Mode == QuizMode.Practice ? "Практика" : "Контроль";

    public string TimeLimitText => $"{NormalizeTimeLimitMinutes(TimeLimitMinutes)} мин";

    public string TimeLimitTooltip =>
        $"Время на тест: {NormalizeTimeLimitMinutes(TimeLimitMinutes)} мин";

    public string MarkScaleText
    {
        get
        {
            if (MarkScaleId is not Guid id)
            {
                return "Без шкалы";
            }

            var scale = _shell.MarkScales.FirstOrDefault(item => item.Id == id);
            return scale?.Name ?? "Без шкалы";
        }
    }

    public string MarkScaleTooltip => $"Шкала отметок: {MarkScaleText}";

    public string QuestionShuffleText => QuestionShuffle switch
    {
        QuestionShuffleMode.None => "Как есть",
        QuestionShuffleMode.ByPoints => "По баллам",
        _ => "Все"
    };

    public bool IsQuestionShuffleNone => QuestionShuffle == QuestionShuffleMode.None;

    public bool IsQuestionShuffleByPoints => QuestionShuffle == QuestionShuffleMode.ByPoints;

    public bool IsQuestionShuffleAll => QuestionShuffle == QuestionShuffleMode.All;

    public bool IsNoMarkScale =>
        MarkScaleId is null || _shell.MarkScales.All(scale => scale.Id != MarkScaleId);

    public ObservableCollection<MarkScaleMenuItem> MarkScaleMenuItems { get; } = [];

    private void RebuildMarkScaleMenuItems()
    {
        MarkScaleMenuItems.Clear();
        MarkScaleMenuItems.Add(MarkScaleMenuItem.None(SetMarkScaleCommand, IsNoMarkScale));
        foreach (var scale in _shell.MarkScales)
        {
            MarkScaleMenuItems.Add(MarkScaleMenuItem.Scale(
                scale.Id,
                scale.Name,
                SetMarkScaleCommand,
                MarkScaleId == scale.Id));
        }

        MarkScaleMenuItems.Add(MarkScaleMenuItem.Separator());
        MarkScaleMenuItems.Add(MarkScaleMenuItem.Configure(ConfigureMarkScalesCommand));
    }

    private void RefreshMarkScaleMenuCheckedState()
    {
        foreach (var item in MarkScaleMenuItems)
        {
            if (item.ToggleType != MenuItemToggleType.Radio)
            {
                continue;
            }

            item.IsChecked = item.IsNoneChoice ? IsNoMarkScale : MarkScaleId == item.ScaleId;
        }
    }

    public ObservableCollection<QuestionEditorViewModel> Questions { get; } = [];

    public event EventHandler? TitleChanged;

    public event EventHandler? QuestionAdded;

    public event EventHandler<QuestionEditorViewModel>? QuestionMoved;

    public event EventHandler<QuestionEditorViewModel>? QuestionRestored;

    partial void OnTitleChanged(string value)
    {
        TitleChanged?.Invoke(this, EventArgs.Empty);
        NotifyEdited();
    }

    partial void OnModeChanged(QuizMode value)
    {
        NotifyEdited();
        _workspace.AttemptsPanel.NotifyMarkScaleChanged();
    }

    partial void OnTimeLimitMinutesChanged(decimal? value)
    {
        // NumericUpDown clears to null while editing; Assist restores on LostFocus.
        if (value is null)
        {
            return;
        }

        if (value.Value == _committedTimeLimitMinutes)
        {
            return;
        }

        _committedTimeLimitMinutes = value.Value;
        NotifyEdited();
    }

    partial void OnMarkScaleIdChanged(Guid? value)
    {
        RefreshMarkScaleMenuCheckedState();
        NotifyEdited();
        _workspace.AttemptsPanel.NotifyMarkScaleChanged();
    }

    partial void OnQuestionShuffleChanged(QuestionShuffleMode value)
    {
        NotifyEdited();
    }

    [RelayCommand]
    private void SetMode(QuizMode mode)
    {
        Mode = mode;
    }

    [RelayCommand]
    private void SetQuestionShuffle(QuestionShuffleMode questionShuffle)
    {
        QuestionShuffle = questionShuffle;
    }

    [RelayCommand]
    private void SetMarkScale(Guid? markScaleId)
    {
        MarkScaleId = markScaleId;
    }

    [RelayCommand]
    private async Task ConfigureMarkScalesAsync()
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return;
        }

        await _shell.ShowMarkScaleSettingsAsync(owner);
        NotifyMarkScalePresentationChanged();
    }

    /// <summary>
    /// After the scale library reloads, clear a deleted selection without marking the quiz dirty.
    /// </summary>
    public void SyncMarkScaleAfterLibraryReload(IReadOnlyList<MarkScaleContent> scales)
    {
        ArgumentNullException.ThrowIfNull(scales);

        if (MarkScaleId is Guid id && scales.All(scale => scale.Id != id))
        {
            _suppressEditNotifications = true;
            try
            {
                MarkScaleId = null;
            }
            finally
            {
                _suppressEditNotifications = false;
            }
        }

        NotifyMarkScalePresentationChanged();
    }

    private void NotifyMarkScalePresentationChanged()
    {
        RebuildMarkScaleMenuItems();
        OnPropertyChanged(nameof(MarkScaleText));
        OnPropertyChanged(nameof(MarkScaleTooltip));
        OnPropertyChanged(nameof(IsNoMarkScale));
    }

    private void OnWorkspacePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(QuizWorkspaceViewModel.IsResultsTabSelected))
        {
            OnPropertyChanged(nameof(IsQuestionsTabSelected));
            OnPropertyChanged(nameof(IsResultsTabSelected));
        }
    }

    /// <summary>
    /// Detach from the long-lived workspace so replaced editors do not accumulate
    /// <see cref="INotifyPropertyChanged.PropertyChanged"/> handlers.
    /// </summary>
    public void Detach()
    {
        Questions.CollectionChanged -= OnQuestionsCollectionChanged;
        _workspace.PropertyChanged -= OnWorkspacePropertyChanged;
    }

    [RelayCommand]
    private void SelectQuestionsTab() => _workspace.IsResultsTabSelected = false;

    [RelayCommand]
    private void SelectResultsTab() => _workspace.IsResultsTabSelected = true;

    private void EnsureQuestionsTabSelected() => _workspace.IsResultsTabSelected = false;

    public void NotifyEdited()
    {
        if (_suppressEditNotifications)
        {
            return;
        }

        _editVersion++;
        IsDirty = true;
        RefreshReadiness();
        RefreshHistoryCommands();
        _ = PersistDebouncedAsync();
        _ = CheckpointHistoryDebouncedAsync();
    }

    public void FlushPendingHistoryCheckpoint()
    {
        CommitHistoryCheckpoint();
    }

    private void RefreshReadiness()
    {
        ReadinessIssues = QuizContentReadiness.Evaluate(ToContent());
        var byId = ReadinessIssues
            .Where(issue => issue.QuestionId is not null)
            .GroupBy(issue => issue.QuestionId!.Value)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<QuizIssue>)group.ToList());

        foreach (var question in Questions)
        {
            question.SetReadinessIssues(
                byId.TryGetValue(question.Id, out var list) ? list : []);
        }
    }

    private async Task PersistDebouncedAsync()
    {
        try
        {
            SaveState = SaveState.Saving;
            await _saveGate.RunAsync(async cancellationToken =>
            {
                await Task.Delay(400, cancellationToken);
                await PersistNowAsync(cancellationToken);
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            OnSaveFailed(ex);
        }
    }

    private async Task CheckpointHistoryDebouncedAsync()
    {
        try
        {
            await _historyGate.RunAsync(async cancellationToken =>
            {
                await Task.Delay(400, cancellationToken);
                CommitHistoryCheckpoint();
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private void CommitHistoryCheckpoint()
    {
        if (_history.TryPushCheckpoint(ToContent()))
        {
            RefreshHistoryCommands();
        }
    }

    private void RefreshHistoryCommands()
    {
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        CommitHistoryCheckpoint();
        var current = ToContent();
        var previous = _history.TryUndo(current);
        if (previous is null)
        {
            RefreshHistoryCommands();
            return;
        }

        EnsureQuestionsTabSelected();
        ApplyHistoryContent(previous);
        RefreshHistoryCommands();
    }

    private bool CanUndo() =>
        _history.CanUndo || !QuizEditHistory.SameEditableContent(ToContent(), _history.Tip);

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        if (!QuizEditHistory.SameEditableContent(ToContent(), _history.Tip))
        {
            // Pending edits branch the history; committing them clears redo.
            CommitHistoryCheckpoint();
            RefreshHistoryCommands();
            return;
        }

        var current = ToContent();
        var next = _history.TryRedo(current);
        if (next is null)
        {
            RefreshHistoryCommands();
            return;
        }

        EnsureQuestionsTabSelected();
        ApplyHistoryContent(next);
        RefreshHistoryCommands();
    }

    private bool CanRedo() =>
        _history.CanRedo && QuizEditHistory.SameEditableContent(ToContent(), _history.Tip);

    private void ApplyHistoryContent(QuizContent content)
    {
        var previousIds = Questions.Select(q => q.Id).ToHashSet();
        ApplyContent(content);
        var restored = Questions.FirstOrDefault(q => !previousIds.Contains(q.Id));
        if (restored is not null)
        {
            FlashQuestion(restored);
            QuestionRestored?.Invoke(this, restored);
        }
    }

    private void ApplyContent(QuizContent content)
    {
        _suppressEditNotifications = true;
        try
        {
            Title = content.Title;
            _updatedAt = content.UpdatedAt;
            // Taking settings stay as edited; they are outside undo/redo.
            Questions.Clear();
            foreach (var question in content.Questions)
            {
                Questions.Add(QuestionEditorViewModel.FromContent(this, question));
            }

            RefreshDisplayNumbers();
            RefreshReadiness();
        }
        finally
        {
            _suppressEditNotifications = false;
        }

        _editVersion++;
        IsDirty = true;
        _ = PersistDebouncedAsync();
    }

    public bool CanAddQuestion => Questions.Count < QuizLimits.MaxQuestionsPerQuiz;

    [RelayCommand(CanExecute = nameof(CanAddQuestion))]
    private void AddQuestion()
    {
        if (!CanAddQuestion)
        {
            return;
        }

        EnsureQuestionsTabSelected();
        Questions.Add(QuestionEditorViewModel.CreateNew(this));
        RefreshDisplayNumbers();
        NotifyQuestionAddabilityChanged();
        NotifyEdited();
        QuestionAdded?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void CopyQuestion(QuestionEditorViewModel? question)
    {
        if (question is null)
        {
            return;
        }

        _workspace.SetCopiedQuestion(question.ToContent());
        _workspace.NotifySuccess($"Скопирован вопрос {question.DisplayNumber}");
    }

    [RelayCommand(CanExecute = nameof(CanPasteQuestion))]
    private void PasteQuestion()
    {
        if (_workspace.CopiedQuestion is not QuestionContent copied)
        {
            return;
        }

        EnsureQuestionsTabSelected();
        AppendClonedQuestion(copied);
        _workspace.NotifySuccess("Вопрос вставлен");
    }

    private bool CanPasteQuestion() => _workspace.HasCopiedQuestion && CanAddQuestion;

    internal void NotifyPasteAvailabilityChanged()
    {
        PasteQuestionCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(PasteTooltip));
    }

    private void AppendClonedQuestion(QuestionContent source)
    {
        if (!CanAddQuestion)
        {
            return;
        }

        var cloned = QuestionClipboard.CloneWithNewIds(source);
        Questions.Add(QuestionEditorViewModel.FromContent(this, cloned));
        RefreshDisplayNumbers();
        NotifyQuestionAddabilityChanged();
        NotifyEdited();
        QuestionAdded?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void RemoveQuestion(QuestionEditorViewModel? question)
    {
        if (question is null)
        {
            return;
        }

        var number = question.DisplayNumber;
        if (!Questions.Remove(question))
        {
            return;
        }

        RefreshDisplayNumbers();
        NotifyQuestionAddabilityChanged();
        NotifyEdited();
        _workspace.NotifySuccess($"Вопрос {number} удалён — Ctrl+Z, чтобы отменить");
    }

    private void NotifyQuestionAddabilityChanged()
    {
        OnPropertyChanged(nameof(CanAddQuestion));
        AddQuestionCommand.NotifyCanExecuteChanged();
        PasteQuestionCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void MoveQuestionUp(QuestionEditorViewModel? question)
    {
        if (question is null)
        {
            return;
        }

        var index = Questions.IndexOf(question);
        if (index > 0)
        {
            Questions.Move(index, index - 1);
            RefreshDisplayNumbers();
            NotifyEdited();
            FlashQuestion(question);
            QuestionMoved?.Invoke(this, question);
        }
    }

    [RelayCommand]
    private void MoveQuestionDown(QuestionEditorViewModel? question)
    {
        if (question is null)
        {
            return;
        }

        var index = Questions.IndexOf(question);
        if (index >= 0 && index < Questions.Count - 1)
        {
            Questions.Move(index, index + 1);
            RefreshDisplayNumbers();
            NotifyEdited();
            FlashQuestion(question);
            QuestionMoved?.Invoke(this, question);
        }
    }

    internal void FlashQuestion(QuestionEditorViewModel question)
    {
        foreach (var other in Questions)
        {
            other.IsJustMoved = ReferenceEquals(other, question);
        }

        _ = FadeMovedFlashAsync(question);
    }

    private async Task FadeMovedFlashAsync(QuestionEditorViewModel question)
    {
        try
        {
            await _movedFlashGate.RunAsync(async cancellationToken =>
            {
                await Task.Delay(800, cancellationToken);
                question.IsJustMoved = false;
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private void OnQuestionsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (QuestionEditorViewModel question in e.OldItems)
            {
                question.Detach();
            }
        }

        if (e.NewItems is not null)
        {
            foreach (QuestionEditorViewModel question in e.NewItems)
            {
                question.Attach();
            }
        }

        OnPropertyChanged(nameof(QuestionsTabHeader));
        NotifyQuestionAddabilityChanged();
    }

    private void RefreshDisplayNumbers()
    {
        foreach (var question in Questions)
        {
            question.NotifyDisplayNumberChanged();
        }
    }

    [RelayCommand]
    private async Task CopyCodeAsync()
    {
        var clipboard = GetClipboard();
        if (clipboard is null || string.IsNullOrWhiteSpace(Code))
        {
            return;
        }

        await clipboard.SetTextAsync(Code);
        _workspace.NotifySuccess("Код скопирован");
    }

    [RelayCommand]
    private async Task CopyQuizUrlAsync()
    {
        if (!TryBuildTakeUrl(out var url))
        {
            return;
        }

        var clipboard = GetClipboard();
        if (clipboard is null)
        {
            return;
        }

        await clipboard.SetTextAsync(url);
        _workspace.NotifySuccess("Адрес скопирован");
    }

    [RelayCommand]
    private async Task TakeInBrowserAsync()
    {
        if (!TryBuildTakeUrl(out var url))
        {
            return;
        }

        try
        {
            await MainViewModel.OpenUriAsync(url);
        }
        catch (Exception ex)
        {
            _workspace.NotifyError(ex.Message);
        }
    }

    [RelayCommand]
    private async Task RegenerateCodeAsync()
    {
        var confirmed = await MainViewModel.ConfirmAsync(
            "Сменить код",
            "Адрес теста изменится. Старая ссылка перестанет работать. Продолжить?");
        if (!confirmed)
        {
            return;
        }

        try
        {
            await SaveQuietAsync();
            var code = await _shell.UseQuizServiceAsync(service => service.RegenerateCode(_id));
            Code = code;
            _workspace.NotifySuccess("Код обновлён");
        }
        catch (QuizSaveException)
        {
            // Already reported by the editor save indicator/toast.
        }
        catch (Exception ex)
        {
            _workspace.NotifyError(ExceptionText.Format(ex));
        }
    }

    private bool TryBuildTakeUrl(out string url)
    {
        url = string.Empty;
        if (string.IsNullOrWhiteSpace(_shell.SelectedUrl))
        {
            _workspace.NotifyWarning("Нет адреса для теста");
            return false;
        }

        if (string.IsNullOrWhiteSpace(Code))
        {
            return false;
        }

        url = $"{_shell.SelectedUrl.TrimEnd('/')}/take/{Code}";
        return true;
    }

    private static IClipboard? GetClipboard()
    {
        var owner = GetOwnerWindow();
        return TopLevel.GetTopLevel(owner)?.Clipboard;
    }

    private static Window? GetOwnerWindow()
    {
        return Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;
    }

    public QuizContent ToContent()
    {
        return new QuizContent(
            _id,
            Title ?? string.Empty,
            Code ?? string.Empty,
            _createdAt,
            _updatedAt,
            Questions.Select(question => question.ToContent()).ToList(),
            Mode,
            NormalizeTimeLimitMinutes(TimeLimitMinutes),
            IsNoMarkScale ? null : MarkScaleId,
            QuestionShuffle);
    }

    private static int NormalizeTimeLimitMinutes(decimal? minutes)
    {
        if (minutes is null)
        {
            return QuizLimits.DefaultTimeLimitMinutes;
        }

        var value = (int)minutes.Value;
        if (value is < QuizLimits.MinTimeLimitMinutes or > QuizLimits.MaxTimeLimitMinutes)
        {
            return QuizLimits.DefaultTimeLimitMinutes;
        }

        return value;
    }

    public async Task SaveQuietAsync()
    {
        FlushPendingHistoryCheckpoint();

        if (!IsDirty)
        {
            return;
        }

        try
        {
            SaveState = SaveState.Saving;
            await _saveGate.RunAsync(PersistNowAsync);
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            OnSaveFailed(ex);
            throw new QuizSaveException(ex);
        }
    }

    private async Task PersistNowAsync(CancellationToken cancellationToken)
    {
        var editVersion = _editVersion;
        var content = ToContent();
        await _shell.UseQuizServiceAsync(service => service.Save(content, cancellationToken));
        cancellationToken.ThrowIfCancellationRequested();
        if (editVersion == _editVersion)
        {
            IsDirty = false;
        }

        MarkSaved();
        _workspace.AttemptsPanel.RefreshNow();
    }

    private void MarkSaved()
    {
        SaveState = SaveState.Saved;
        SaveError = string.Empty;
        _saveFailureNotified = false;
        _ = FadeSavedStatusAsync();
    }

    private async Task FadeSavedStatusAsync()
    {
        try
        {
            await _savedFadeGate.RunAsync(async cancellationToken =>
            {
                await Task.Delay(2500, cancellationToken);
                if (SaveState == SaveState.Saved)
                {
                    SaveState = SaveState.Idle;
                }
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private void OnSaveFailed(Exception ex)
    {
        SaveState = SaveState.Failed;
        SaveError = ex.Message;
        if (_saveFailureNotified)
        {
            return;
        }

        _saveFailureNotified = true;
        _workspace.NotifyError(ExceptionText.Format(ex));
    }

    private sealed class DebounceGate
    {
        private CancellationTokenSource? _cts;

        public async Task RunAsync(Func<CancellationToken, Task> action)
        {
            if (_cts is not null)
            {
                await _cts.CancelAsync();
                _cts.Dispose();
            }

            var cts = new CancellationTokenSource();
            _cts = cts;
            await action(cts.Token);
        }
    }
}
