using System.Diagnostics;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class QuizEditorViewModel
{
    public event EventHandler<QuestionEditorViewModel>? QuestionsGenerated;

    public string GenerateQuestionsTooltip =>
        CanAddQuestion
            ? "Сгенерировать вопросы…"
            : $"Достигнут лимит вопросов ({QuizLimits.MaxQuestionsPerQuiz})";

    public string AddQuestionTooltip =>
        CanAddQuestion
            ? "Добавить вопрос"
            : $"Достигнут лимит вопросов ({QuizLimits.MaxQuestionsPerQuiz})";

    internal Func<QuizContent, int, Task<GeneratedQuestionsResult?>>? ShowGenerateQuestionsDialogAsync { get; set; }

    [RelayCommand(CanExecute = nameof(CanAddQuestion))]
    private async Task GenerateQuestionsAsync()
    {
        if (!CanAddQuestion)
        {
            return;
        }

        FlushPendingHistoryCheckpoint();
        var snapshot = ToContent();
        var attemptCount = AttemptsPanel.TotalResultsCount;
        var generated = ShowGenerateQuestionsDialogAsync is not null
            ? await ShowGenerateQuestionsDialogAsync(snapshot, attemptCount)
            : await ShowGenerateQuestionsWindowAsync(snapshot, attemptCount);
        if (generated is { Questions.Count: > 0 })
        {
            AppendGeneratedQuestions(generated.Questions, generated.RequestedCount);
        }
    }

    internal void AppendGeneratedQuestions(IReadOnlyList<QuestionContent> generatedQuestions, int requestedCount)
    {
        ArgumentNullException.ThrowIfNull(generatedQuestions);
        var remaining = QuizLimits.MaxQuestionsPerQuiz - Questions.Count;
        if (remaining <= 0 || generatedQuestions.Count == 0)
        {
            return;
        }

        var toAdd = generatedQuestions.Take(remaining).ToList();
        if (toAdd.Count == 0)
        {
            return;
        }

        EnsureQuestionsTabSelected();
        CommitHistoryCheckpoint();
        var addedViewModels = AddGeneratedQuestionViewModels(toAdd);
        RefreshDisplayNumbers();
        NotifyQuestionAddabilityChanged();
        RefreshReadiness();
        CommitHistoryCheckpoint();
        _editVersion++;
        IsDirty = true;
        RefreshHistoryCommands();
        _ = PersistDebouncedAsync();
        FlashQuestions(addedViewModels);
        QuestionsGenerated?.Invoke(this, addedViewModels[0]);
        _workspace.NotifySuccess(FormatQuestionsAddedMessage(addedViewModels.Count, requestedCount));
    }

    internal static string FormatQuestionsAddedMessage(int added, int requested)
    {
        var word = RussianCopy.Plural(added, "вопрос", "вопроса", "вопросов");
        var verb = added % 10 == 1 && added % 100 != 11 ? "Добавлен" : "Добавлено";
        var undo = "Ctrl+Z, чтобы отменить";
        if (added >= requested)
        {
            return $"{verb} {added} {word} — {undo}";
        }

        return $"{verb} {added} {word} из {requested} (остальные отброшены при проверке) — {undo}";
    }

    internal void FlashQuestions(IReadOnlyList<QuestionEditorViewModel> targets)
    {
        ArgumentNullException.ThrowIfNull(targets);
        var flashed = targets.ToHashSet();
        foreach (var question in Questions)
        {
            question.IsJustMoved = flashed.Contains(question);
        }

        _ = FadeMovedFlashAsync(targets);
    }

    private async Task<GeneratedQuestionsResult?> ShowGenerateQuestionsWindowAsync(
        QuizContent snapshot,
        int attemptCount)
    {
        var owner = ShellDialogs.GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var viewModel = new GenerateQuestionsViewModel(_shell, snapshot, attemptCount);
        var window = new GenerateQuestionsWindow
        {
            DataContext = viewModel
        };
        viewModel.CloseRequested = window.Close;
        ShellDialogs.BindMaterialPickers(viewModel, window);
        viewModel.ShowSettingsAsync = () => _shell.ShowLlmSettingsAsync(window);
        GenerationDialogClosing.Bind(window, viewModel.ShouldCancelWindowClose);
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
        return viewModel.Result;
    }

    private List<QuestionEditorViewModel> AddGeneratedQuestionViewModels(List<QuestionContent> toAdd)
    {
        var addedViewModels = new List<QuestionEditorViewModel>(toAdd.Count);
        _suppressEditNotifications = true;
        try
        {
            foreach (var item in toAdd)
            {
                var viewModel = QuestionEditorViewModel.FromContent(
                    this,
                    QuestionClipboard.CloneWithNewIds(item));
                Questions.Add(viewModel);
                addedViewModels.Add(viewModel);
            }
        }
        finally
        {
            _suppressEditNotifications = false;
        }

        return addedViewModels;
    }

    private async Task FadeMovedFlashAsync(IReadOnlyList<QuestionEditorViewModel> targets)
    {
        try
        {
            await _movedFlashGate.RunAsync(async cancellationToken =>
            {
                await Task.Delay(800, cancellationToken);
                foreach (var question in targets)
                {
                    question.IsJustMoved = false;
                }
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
    }
}
