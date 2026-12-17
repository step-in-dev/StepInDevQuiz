using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizEditorGenerateQuestionsTests
{
    [Test]
    public void GenerateQuestionsCommand_DisabledAtCapacity_UpdatesTooltip()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(QuizLimits.MaxQuestionsPerQuiz));

        Assert.That(host.Editor.CanAddQuestion, Is.False);
        Assert.That(host.Editor.GenerateQuestionsCommand.CanExecute(null), Is.False);
        Assert.That(
            host.Editor.GenerateQuestionsTooltip,
            Is.EqualTo($"Достигнут лимит вопросов ({QuizLimits.MaxQuestionsPerQuiz})"));
        Assert.That(
            host.Editor.AddQuestionTooltip,
            Is.EqualTo($"Достигнут лимит вопросов ({QuizLimits.MaxQuestionsPerQuiz})"));

        using var ready = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        Assert.That(ready.Editor.GenerateQuestionsCommand.CanExecute(null), Is.True);
        Assert.That(ready.Editor.GenerateQuestionsTooltip, Is.EqualTo("Сгенерировать вопросы…"));
        Assert.That(ready.Editor.AddQuestionTooltip, Is.EqualTo("Добавить вопрос"));
    }

    [Test]
    public void AddQuestionTooltip_RaisesPropertyChangedWhenReachingAndLeavingCapacity()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.ManyQuestionsQuiz(QuizLimits.MaxQuestionsPerQuiz - 1));
        Assert.That(host.Editor.AddQuestionTooltip, Is.EqualTo("Добавить вопрос"));

        var changed = new HashSet<string>();
        host.Editor.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is not null)
            {
                changed.Add(args.PropertyName);
            }
        };

        host.Editor.AddQuestionCommand.Execute(null);
        Assert.That(
            host.Editor.AddQuestionTooltip,
            Is.EqualTo($"Достигнут лимит вопросов ({QuizLimits.MaxQuestionsPerQuiz})"));
        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.AddQuestionTooltip)));

        changed.Clear();
        host.Editor.RemoveQuestionCommand.Execute(host.Editor.Questions[^1]);
        Assert.That(host.Editor.AddQuestionTooltip, Is.EqualTo("Добавить вопрос"));
        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.AddQuestionTooltip)));
    }

    [Test]
    public void AppendGeneratedQuestions_AppendsAtEndWithoutChangingExisting()
    {
        var imageQuestion = QuizContentFixtures.SingleChoiceQuestion("With image") with { ImageId = "img-1" };
        var existingId = imageQuestion.Id;
        var content = new QuizContent(
            Guid.NewGuid(),
            "Дроби",
            "AAAA2B",
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt,
            [imageQuestion]);
        using var host = new EditorTestHost(content);

        host.Editor.AppendGeneratedQuestions(
            [
                QuizContentFixtures.SingleChoiceQuestion("Generated A"),
                QuizContentFixtures.SingleChoiceQuestion("Generated B")
            ],
            requestedCount: 2);

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(3));
        Assert.That(host.Editor.Questions[0].Id, Is.EqualTo(existingId));
        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo("With image"));
        Assert.That(host.Editor.Questions[0].ImageId, Is.EqualTo("img-1"));
        Assert.That(host.Editor.Questions[1].Prompt, Is.EqualTo("Generated A"));
        Assert.That(host.Editor.Questions[2].Prompt, Is.EqualTo("Generated B"));
        Assert.That(host.Editor.Questions[1].Id, Is.Not.EqualTo(existingId));
    }

    [Test]
    public void AppendGeneratedQuestions_SingleUndoRemovesWholeBatch()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: "Original"));
        host.Editor.Questions[0].Prompt = "Edited";
        host.Editor.FlushPendingHistoryCheckpoint();

        host.Editor.AppendGeneratedQuestions(
            [
                QuizContentFixtures.SingleChoiceQuestion("G1"),
                QuizContentFixtures.SingleChoiceQuestion("G2"),
                QuizContentFixtures.SingleChoiceQuestion("G3")
            ],
            requestedCount: 3);

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(4));
        host.Editor.UndoCommand.Execute(null);

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(1));
        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo("Edited"));

        host.Editor.RedoCommand.Execute(null);
        Assert.That(host.Editor.Questions, Has.Count.EqualTo(4));
        Assert.That(
            host.Editor.Questions.Select(question => question.Prompt),
            Is.EqualTo((string[])["Edited", "G1", "G2", "G3"]));
    }

    [Test]
    public void AppendGeneratedQuestions_SwitchesToQuestionsTabFlashesAndRaisesEvent()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        host.Editor.SelectResultsTabCommand.Execute(null);
        Assert.That(host.Editor.IsResultsTabSelected, Is.True);

        QuestionEditorViewModel? firstAdded = null;
        host.Editor.QuestionsGenerated += (_, question) => firstAdded = question;

        host.Editor.AppendGeneratedQuestions(
            [
                QuizContentFixtures.SingleChoiceQuestion("G1"),
                QuizContentFixtures.SingleChoiceQuestion("G2")
            ],
            requestedCount: 2);

        Assert.That(host.Editor.IsQuestionsTabSelected, Is.True);
        Assert.That(firstAdded, Is.SameAs(host.Editor.Questions[1]));
        Assert.That(host.Editor.Questions[0].IsJustMoved, Is.False);
        Assert.That(host.Editor.Questions[1].IsJustMoved, Is.True);
        Assert.That(host.Editor.Questions[2].IsJustMoved, Is.True);
    }

    [Test]
    public void FormatQuestionsAddedMessage_UsesRussianPluralsAndPartialNotice()
    {
        Assert.That(
            QuizEditorViewModel.FormatQuestionsAddedMessage(1, 1),
            Is.EqualTo("Добавлен 1 вопрос — Ctrl+Z, чтобы отменить"));
        Assert.That(
            QuizEditorViewModel.FormatQuestionsAddedMessage(2, 2),
            Is.EqualTo("Добавлено 2 вопроса — Ctrl+Z, чтобы отменить"));
        Assert.That(
            QuizEditorViewModel.FormatQuestionsAddedMessage(5, 5),
            Is.EqualTo("Добавлено 5 вопросов — Ctrl+Z, чтобы отменить"));
        Assert.That(
            QuizEditorViewModel.FormatQuestionsAddedMessage(3, 5),
            Is.EqualTo("Добавлено 3 вопроса из 5 (остальные отброшены при проверке) — Ctrl+Z, чтобы отменить"));
        Assert.That(
            QuizEditorViewModel.FormatQuestionsAddedMessage(21, 21),
            Is.EqualTo("Добавлен 21 вопрос — Ctrl+Z, чтобы отменить"));
        Assert.That(
            QuizEditorViewModel.FormatQuestionsAddedMessage(1, 5),
            Is.EqualTo("Добавлен 1 вопрос из 5 (остальные отброшены при проверке) — Ctrl+Z, чтобы отменить"));
    }

    [Test]
    public void AppendGeneratedQuestions_ToastsFullAndPartialBatches()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());

        host.Editor.AppendGeneratedQuestions(
            [QuizContentFixtures.SingleChoiceQuestion("G1")],
            requestedCount: 1);
        Assert.That(host.Notifier.Successes.Single(), Is.EqualTo("Добавлен 1 вопрос — Ctrl+Z, чтобы отменить"));

        host.Notifier.Clear();
        host.Editor.AppendGeneratedQuestions(
            [
                QuizContentFixtures.SingleChoiceQuestion("G2"),
                QuizContentFixtures.SingleChoiceQuestion("G3")
            ],
            requestedCount: 5);
        Assert.That(
            host.Notifier.Successes.Single(),
            Is.EqualTo("Добавлено 2 вопроса из 5 (остальные отброшены при проверке) — Ctrl+Z, чтобы отменить"));
    }

    [Test]
    public async Task GenerateQuestionsCommand_AppendsDialogResult()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        host.Editor.ShowGenerateQuestionsDialogAsync = (_, attemptCount) =>
        {
            Assert.That(attemptCount, Is.EqualTo(0));
            return Task.FromResult<GeneratedQuestionsResult?>(
                new GeneratedQuestionsResult([QuizContentFixtures.SingleChoiceQuestion("From dialog")], 1));
        };

        await host.Editor.GenerateQuestionsCommand.ExecuteAsync(null);

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(2));
        Assert.That(host.Editor.Questions[1].Prompt, Is.EqualTo("From dialog"));
    }
}
