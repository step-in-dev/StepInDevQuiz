using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class QuizEditorViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;
    private readonly QuizWorkspaceViewModel _workspace;
    private readonly Guid _id;
    private readonly DateTimeOffset _createdAt;
    private readonly DebounceGate _saveGate = new();
    private DateTimeOffset _updatedAt;
    private bool _suppressEditNotifications;
    private int _editVersion;

    public QuizEditorViewModel(MainViewModel shell, QuizWorkspaceViewModel workspace, QuizDraft draft)
    {
        _shell = shell;
        _workspace = workspace;
        _id = draft.Id;
        _createdAt = draft.CreatedAt;
        _updatedAt = draft.UpdatedAt;
        _suppressEditNotifications = true;
        Title = draft.Title;

        Questions.CollectionChanged += OnQuestionsCollectionChanged;

        foreach (var question in draft.Questions)
        {
            Questions.Add(QuestionEditorViewModel.FromDraft(this, question));
        }

        RefreshDisplayNumbers();
        RefreshReadiness();
        _suppressEditNotifications = false;
    }

    public Guid Id => _id;

    public bool IsDirty { get; private set; }

    public string PasteTooltip =>
        _workspace.HasCopiedQuestion
            ? $"Вставить: {_workspace.CopiedQuestionPreview}"
            : "Вставить";

    [ObservableProperty]
    public partial string Title { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReady))]
    [NotifyPropertyChangedFor(nameof(HasReadinessIssues))]
    public partial IReadOnlyList<QuizIssue> ReadinessIssues { get; set; } = [];

    public bool IsReady => ReadinessIssues.Count == 0;

    public bool HasReadinessIssues => ReadinessIssues.Count > 0;

    public ObservableCollection<QuestionEditorViewModel> Questions { get; } = [];

    public event EventHandler? TitleChanged;

    public event EventHandler? ReadinessChanged;

    public event EventHandler? QuestionAdded;

    partial void OnTitleChanged(string value)
    {
        TitleChanged?.Invoke(this, EventArgs.Empty);
        NotifyEdited();
    }

    public void NotifyEdited()
    {
        if (_suppressEditNotifications)
        {
            return;
        }

        _editVersion++;
        IsDirty = true;
        RefreshReadiness();
        _ = PersistDebouncedAsync();
    }

    private void RefreshReadiness()
    {
        ReadinessIssues = QuizDraftReadiness.Evaluate(ToDraft());
        ReadinessChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task PersistDebouncedAsync()
    {
        try
        {
            Status = "Сохранение…";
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
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private void AddQuestion()
    {
        Questions.Add(QuestionEditorViewModel.CreateNew(this));
        RefreshDisplayNumbers();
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

        _workspace.SetCopiedQuestion(question.ToDraft());
        Status = $"Скопирован вопрос {question.DisplayNumber}";
    }

    [RelayCommand(CanExecute = nameof(CanPasteQuestion))]
    private void PasteQuestion()
    {
        if (_workspace.CopiedQuestion is not QuestionDraft copied)
        {
            return;
        }

        AppendClonedQuestion(copied);
        Status = "Вопрос вставлен";
    }

    private bool CanPasteQuestion() => _workspace.HasCopiedQuestion;

    internal void NotifyPasteAvailabilityChanged()
    {
        PasteQuestionCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(PasteTooltip));
    }

    private void AppendClonedQuestion(QuestionDraft source)
    {
        var cloned = QuestionDraftClipboard.CloneWithNewIds(source);
        Questions.Add(QuestionEditorViewModel.FromDraft(this, cloned));
        RefreshDisplayNumbers();
        NotifyEdited();
        QuestionAdded?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void RemoveQuestion(QuestionEditorViewModel? question)
    {
        if (question is not null)
        {
            Questions.Remove(question);
            RefreshDisplayNumbers();
            NotifyEdited();
        }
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
        }
    }

    private static void OnQuestionsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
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
    }

    private void RefreshDisplayNumbers()
    {
        foreach (var question in Questions)
        {
            question.NotifyDisplayNumberChanged();
        }
    }

    public QuizDraft ToDraft()
    {
        return new QuizDraft(
            _id,
            Title ?? string.Empty,
            _createdAt,
            _updatedAt,
            Questions.Select(question => question.ToDraft()).ToList());
    }

    public async Task SaveQuietAsync()
    {
        if (!IsDirty)
        {
            return;
        }

        try
        {
            await _saveGate.RunAsync(PersistNowAsync);
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private async Task PersistNowAsync(CancellationToken cancellationToken)
    {
        var editVersion = _editVersion;
        var draft = ToDraft();
        await _shell.UseDraftServiceAsync(service => service.Save(draft, cancellationToken));
        cancellationToken.ThrowIfCancellationRequested();
        if (editVersion == _editVersion)
        {
            IsDirty = false;
        }

        Status = "Сохранено.";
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
