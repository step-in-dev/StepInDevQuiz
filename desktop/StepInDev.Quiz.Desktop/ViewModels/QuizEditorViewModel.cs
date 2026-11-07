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
        OverrideTakingSettings = content.OverrideTakingSettings;
        CollectStudentInfo = content.CollectStudentInfo;
        HasTimeLimit = content.TimeLimitMinutes is not null;
        TimeLimitMinutes = content.TimeLimitMinutes ?? QuizLimits.DefaultTimeLimitMinutes;
        _committedTimeLimitMinutes = TimeLimitMinutes ?? QuizLimits.DefaultTimeLimitMinutes;

        Questions.CollectionChanged += OnQuestionsCollectionChanged;
        _workspace.PropertyChanged += OnWorkspacePropertyChanged;
        _shell.PropertyChanged += OnShellPropertyChanged;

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
    [NotifyPropertyChangedFor(nameof(EffectiveCollectStudentInfo))]
    [NotifyPropertyChangedFor(nameof(EffectiveStudentInfoText))]
    [NotifyPropertyChangedFor(nameof(EffectiveStudentInfoTooltip))]
    [NotifyPropertyChangedFor(nameof(EffectiveStudentInfoSourceText))]
    [NotifyPropertyChangedFor(nameof(IsStudentInfoOverridden))]
    [NotifyPropertyChangedFor(nameof(EffectiveTimeLimitMinutes))]
    [NotifyPropertyChangedFor(nameof(EffectiveHasTimeLimit))]
    [NotifyPropertyChangedFor(nameof(EffectiveTimeLimitText))]
    [NotifyPropertyChangedFor(nameof(EffectiveTimeLimitTooltip))]
    [NotifyPropertyChangedFor(nameof(EffectiveTimeLimitSourceText))]
    [NotifyPropertyChangedFor(nameof(IsTimeLimitOverridden))]
    [NotifyPropertyChangedFor(nameof(IsTimeLimitInputEnabled))]
    public partial bool OverrideTakingSettings { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectiveCollectStudentInfo))]
    [NotifyPropertyChangedFor(nameof(EffectiveStudentInfoText))]
    [NotifyPropertyChangedFor(nameof(EffectiveStudentInfoTooltip))]
    public partial bool CollectStudentInfo { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectiveTimeLimitMinutes))]
    [NotifyPropertyChangedFor(nameof(EffectiveHasTimeLimit))]
    [NotifyPropertyChangedFor(nameof(EffectiveTimeLimitText))]
    [NotifyPropertyChangedFor(nameof(EffectiveTimeLimitTooltip))]
    [NotifyPropertyChangedFor(nameof(IsTimeLimitInputEnabled))]
    public partial bool HasTimeLimit { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectiveTimeLimitMinutes))]
    [NotifyPropertyChangedFor(nameof(EffectiveHasTimeLimit))]
    [NotifyPropertyChangedFor(nameof(EffectiveTimeLimitText))]
    [NotifyPropertyChangedFor(nameof(EffectiveTimeLimitTooltip))]
    public partial decimal? TimeLimitMinutes { get; set; } = QuizLimits.DefaultTimeLimitMinutes;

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

    public bool EffectiveCollectStudentInfo =>
        OverrideTakingSettings ? CollectStudentInfo : _shell.CollectStudentInfo;

    public int? EffectiveTimeLimitMinutes
    {
        get
        {
            if (OverrideTakingSettings)
            {
                return ResolveContentTimeLimitMinutes();
            }

            if (!_shell.LimitTime)
            {
                return null;
            }

            return NormalizeShellTimeLimitMinutes(_shell.TimeLimitMinutes);
        }
    }

    public bool EffectiveHasTimeLimit => EffectiveTimeLimitMinutes is not null;

    public bool IsStudentInfoOverridden => OverrideTakingSettings;

    public bool IsTimeLimitOverridden => OverrideTakingSettings;

    public string EffectiveStudentInfoText =>
        EffectiveCollectStudentInfo ? "ФИО" : "Без ФИО";

    public string EffectiveStudentInfoSourceText =>
        IsStudentInfoOverridden ? "этот тест" : "все тесты";

    public string EffectiveStudentInfoTooltip
    {
        get
        {
            var state = EffectiveCollectStudentInfo
                ? "Сбор ФИО и результатов включён"
                : "Сбор ФИО и результатов выключен";
            var source = IsStudentInfoOverridden ? "этот тест" : "все тесты";
            return $"{state} ({source})";
        }
    }

    public string EffectiveTimeLimitText =>
        EffectiveTimeLimitMinutes is int minutes ? $"{minutes} мин" : "Без лимита";

    public string EffectiveTimeLimitSourceText =>
        IsTimeLimitOverridden ? "этот тест" : "все тесты";

    public string EffectiveTimeLimitTooltip
    {
        get
        {
            var state = EffectiveTimeLimitMinutes is int minutes
                ? $"Ограничение времени: {minutes} мин"
                : "Без ограничения времени";
            var source = IsTimeLimitOverridden ? "этот тест" : "все тесты";
            return $"{state} ({source})";
        }
    }

    public bool IsTimeLimitInputEnabled => OverrideTakingSettings && HasTimeLimit;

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

    partial void OnOverrideTakingSettingsChanged(bool value) => NotifyEdited();

    partial void OnCollectStudentInfoChanged(bool value) => NotifyEdited();

    partial void OnHasTimeLimitChanged(bool value)
    {
        if (value && TimeLimitMinutes is null)
        {
            TimeLimitMinutes = QuizLimits.DefaultTimeLimitMinutes;
        }

        NotifyEdited();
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

    private void OnWorkspacePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(QuizWorkspaceViewModel.IsResultsTabSelected))
        {
            OnPropertyChanged(nameof(IsQuestionsTabSelected));
            OnPropertyChanged(nameof(IsResultsTabSelected));
        }
    }

    private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.CollectStudentInfo)
            or nameof(MainViewModel.LimitTime)
            or nameof(MainViewModel.TimeLimitMinutes))
        {
            NotifyEffectiveTakingSettingsChanged();
        }
    }

    private void NotifyEffectiveTakingSettingsChanged()
    {
        OnPropertyChanged(nameof(EffectiveCollectStudentInfo));
        OnPropertyChanged(nameof(EffectiveTimeLimitMinutes));
        OnPropertyChanged(nameof(EffectiveHasTimeLimit));
        OnPropertyChanged(nameof(EffectiveStudentInfoText));
        OnPropertyChanged(nameof(EffectiveStudentInfoSourceText));
        OnPropertyChanged(nameof(EffectiveStudentInfoTooltip));
        OnPropertyChanged(nameof(IsStudentInfoOverridden));
        OnPropertyChanged(nameof(EffectiveTimeLimitText));
        OnPropertyChanged(nameof(EffectiveTimeLimitSourceText));
        OnPropertyChanged(nameof(EffectiveTimeLimitTooltip));
        OnPropertyChanged(nameof(IsTimeLimitOverridden));
    }

    /// <summary>
    /// Detach from the long-lived workspace so replaced editors do not accumulate
    /// <see cref="INotifyPropertyChanged.PropertyChanged"/> handlers.
    /// </summary>
    public void Detach()
    {
        Questions.CollectionChanged -= OnQuestionsCollectionChanged;
        _workspace.PropertyChanged -= OnWorkspacePropertyChanged;
        _shell.PropertyChanged -= OnShellPropertyChanged;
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
            OverrideTakingSettings,
            CollectStudentInfo,
            ResolveContentTimeLimitMinutes());
    }

    private int? ResolveContentTimeLimitMinutes()
    {
        if (!HasTimeLimit)
        {
            return null;
        }

        return NormalizeShellTimeLimitMinutes(TimeLimitMinutes);
    }

    private static int NormalizeShellTimeLimitMinutes(decimal? minutes)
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
