using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuestionEditorViewModelTests
{
    [Test]
    public void TypeOptions_IsSharedAcrossQuestions()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var first = QuestionEditorViewModel.CreateNew(host.Editor);
        var second = QuestionEditorViewModel.CreateNew(host.Editor);

        Assert.That(first.TypeOptions, Is.SameAs(second.TypeOptions));
        Assert.That(first.TypeOptions, Has.Count.EqualTo(5));
    }

    [Test]
    public void ChoicesSectionHeader_AndAddChoiceTooltip_FollowType()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];

        Assert.That(question.ChoicesSectionHeader, Is.EqualTo("Варианты"));
        Assert.That(question.AddChoiceTooltip, Is.EqualTo("Добавить вариант"));

        question.Type = QuestionType.Order;
        Assert.That(question.ChoicesSectionHeader, Is.EqualTo("Шаги"));
        Assert.That(question.AddChoiceTooltip, Is.EqualTo("Добавить шаг"));

        question.Type = QuestionType.Matching;
        Assert.That(question.ChoicesSectionHeader, Is.EqualTo("Пары"));
        Assert.That(question.AddChoiceTooltip, Is.EqualTo("Добавить пару"));
    }

    [Test]
    public void CreateNew_StartsAsSingleChoiceWithTwoChoices()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());

        var question = QuestionEditorViewModel.CreateNew(host.Editor);

        Assert.That(question.Type, Is.EqualTo(QuestionType.SingleChoice));
        Assert.That(question.Choices, Has.Count.EqualTo(2));
        Assert.That(question.IsChoiceQuestion, Is.True);
        Assert.That(question.Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
    }

    [Test]
    public void ToContent_PreservesPoints()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var question = QuestionEditorViewModel.CreateNew(host.Editor);
        question.Points = 5;

        var content = question.ToContent();

        Assert.That(content.Points, Is.EqualTo(5));
    }

    [Test]
    public void ToContent_AfterClearedPoints_KeepsLastCommittedValue()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var question = QuestionEditorViewModel.CreateNew(host.Editor);
        question.Points = 4;
        question.Points = null;

        var content = question.ToContent();

        Assert.That(question.Points, Is.Null);
        Assert.That(content.Points, Is.EqualTo(4));
    }

    [Test]
    public void FromContent_MultipleChoice_KeepsAllCorrectAnswers()
    {
        var content = new QuizContent(
            Guid.NewGuid(),
            "Multi",
            "AAAA2B",
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Which print True?",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(Guid.NewGuid(), "abc == abc", true),
                        new ChoiceContent(Guid.NewGuid(), "lo in Hello", true),
                        new ChoiceContent(Guid.NewGuid(), "xyz in Hello", false),
                        new ChoiceContent(Guid.NewGuid(), "abc > xyz", false)
                    ])
            ]);

        using var host = new EditorTestHost(content);
        var question = host.Editor.Questions[0];

        Assert.That(question.Type, Is.EqualTo(QuestionType.MultipleChoice));
        Assert.That(question.Choices.Select(choice => choice.IsCorrect), Is.EqualTo([true, true, false, false]));
    }

    [Test]
    public void Type_OpenText_ClearsChoices()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];

        question.Type = QuestionType.OpenText;

        Assert.That(question.Choices, Is.Empty);
        Assert.That(question.IsOpenText, Is.True);
        Assert.That(question.HasChoices, Is.False);
    }

    [Test]
    public void Type_Order_EnsuresAtLeastThreeSteps()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        Assert.That(question.Choices, Has.Count.EqualTo(2));

        question.Type = QuestionType.Order;

        Assert.That(question.Choices, Has.Count.GreaterThanOrEqualTo(3));
        Assert.That(question.IsOrder, Is.True);
        Assert.That(question.Choices.All(c => !c.IsCorrect), Is.True);
    }

    [Test]
    public void Type_Matching_ClampsPairCountAndCanAdd()
    {
        var choices = Enumerable.Range(0, QuizLimits.MaxMatchingPairs + 1)
            .Select(i => new ChoiceContent(Guid.NewGuid(), $"T{i}", false, $"M{i}"))
            .ToList();
        var content = new QuizContent(
            Guid.NewGuid(),
            "Matching",
            "AAAA2B",
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Match",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    choices)
            ]);

        using var host = new EditorTestHost(content);
        var question = host.Editor.Questions[0];

        question.Type = QuestionType.Matching;

        Assert.That(question.Choices, Has.Count.EqualTo(QuizLimits.MaxMatchingPairs));
        Assert.That(question.CanAddMatchingPair, Is.False);
        question.AddChoiceCommand.Execute(null);
        Assert.That(question.Choices, Has.Count.EqualTo(QuizLimits.MaxMatchingPairs));

        question.RemoveChoiceCommand.Execute(question.Choices[^1]);
        Assert.That(question.CanAddMatchingPair, Is.True);
        question.AddChoiceCommand.Execute(null);
        Assert.That(question.Choices, Has.Count.EqualTo(QuizLimits.MaxMatchingPairs));
    }

    [Test]
    public void Type_Matching_FromFewerChoices_PadsToThree()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];

        question.Type = QuestionType.Matching;

        Assert.That(question.Choices, Has.Count.EqualTo(3));
        Assert.That(question.CanAddMatchingPair, Is.True);
    }

    [Test]
    public void Type_MatchingAtCap_ToSingleChoice_ReenablesAddChoice()
    {
        var choices = Enumerable.Range(0, QuizLimits.MaxMatchingPairs)
            .Select(i => new ChoiceContent(Guid.NewGuid(), $"T{i}", false, $"M{i}"))
            .ToList();
        var content = new QuizContent(
            Guid.NewGuid(),
            "Matching",
            "AAAA2B",
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Match",
                    QuestionType.Matching,
                    string.Empty,
                    choices)
            ]);

        using var host = new EditorTestHost(content);
        var question = host.Editor.Questions[0];

        Assert.That(question.CanAddChoice, Is.False);
        Assert.That(question.AddChoiceCommand.CanExecute(null), Is.False);

        question.Type = QuestionType.SingleChoice;

        Assert.That(question.CanAddChoice, Is.True);
        Assert.That(question.AddChoiceCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void AddChoice_StopsAtMaxChoicesPerQuestion()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];

        while (question.Choices.Count < QuizLimits.MaxChoicesPerQuestion)
        {
            Assert.That(question.CanAddChoice, Is.True);
            question.AddChoiceCommand.Execute(null);
        }

        Assert.That(question.Choices, Has.Count.EqualTo(QuizLimits.MaxChoicesPerQuestion));
        Assert.That(question.CanAddChoice, Is.False);
        question.AddChoiceCommand.Execute(null);
        Assert.That(question.Choices, Has.Count.EqualTo(QuizLimits.MaxChoicesPerQuestion));
    }

    [Test]
    public void Type_SingleChoice_CollapsesMultipleCorrectMarks()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        question.Type = QuestionType.MultipleChoice;
        question.Choices[0].IsCorrect = true;
        question.Choices[1].IsCorrect = true;
        Assert.That(question.Choices.Count(c => c.IsCorrect), Is.EqualTo(2));

        question.Type = QuestionType.SingleChoice;

        Assert.That(question.Choices.Count(c => c.IsCorrect), Is.EqualTo(1));
        Assert.That(question.IsSingleChoice, Is.True);
    }

    [Test]
    public void PromptChange_MarksEditorDirty()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());

        host.Editor.Questions[0].Prompt = "Updated prompt";

        Assert.That(host.Editor.IsDirty, Is.True);
    }

    [Test]
    public void MoveChoice_FirstToLast_ReordersAndMarksDirty()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        Assert.That(host.Editor.IsDirty, Is.False);
        var first = question.Choices[0];

        question.MoveChoice(first, question.Choices.Count);

        Assert.That(question.Choices.Select(c => c.Text), Is.EqualTo(["B", "A"]));
        Assert.That(host.Editor.IsDirty, Is.True);
    }

    [Test]
    public void MoveChoice_LastToFirst_Reorders()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        question.AddChoiceCommand.Execute(null);
        question.Choices[2].Text = "C";
        var last = question.Choices[^1];

        question.MoveChoice(last, 0);

        Assert.That(question.Choices.Select(c => c.Text), Is.EqualTo(["C", "A", "B"]));
    }

    [Test]
    public void MoveChoice_AdjacentSlot_IsNoOpAndDoesNotMarkDirty()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        Assert.That(host.Editor.IsDirty, Is.False);
        var ids = question.Choices.Select(c => c.Id).ToArray();

        question.MoveChoice(question.Choices[0], 1);
        question.MoveChoice(question.Choices[1], 2);

        Assert.That(question.Choices.Select(c => c.Id), Is.EqualTo(ids));
        Assert.That(host.Editor.IsDirty, Is.False);
    }

    [Test]
    public void MoveChoice_OutOfRange_ClampsToEnds()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        question.AddChoiceCommand.Execute(null);
        question.Choices[2].Text = "C";

        question.MoveChoice(question.Choices[0], 100);

        Assert.That(question.Choices.Select(c => c.Text), Is.EqualTo(["B", "C", "A"]));

        question.MoveChoice(question.Choices[^1], -5);

        Assert.That(question.Choices.Select(c => c.Text), Is.EqualTo(["A", "B", "C"]));
    }

    [Test]
    public void MoveChoice_ChoiceFromOtherQuestion_IsIgnored()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var first = host.Editor.Questions[0];
        host.Editor.AddQuestionCommand.Execute(null);
        var foreign = host.Editor.Questions[1].Choices[0];
        var ids = first.Choices.Select(c => c.Id).ToArray();

        first.MoveChoice(foreign, 0);

        Assert.That(first.Choices.Select(c => c.Id), Is.EqualTo(ids));
    }

    [Test]
    public void ImageId_RoundTripsThroughToContentAndClipboard()
    {
        var imageId = new string('a', 64);
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];

        question.ImageId = imageId;

        Assert.That(question.HasImage, Is.True);
        Assert.That(question.ImagePreview, Is.Null);
        Assert.That(question.ToContent().ImageId, Is.EqualTo(imageId));
        Assert.That(QuestionClipboard.CloneWithNewIds(question.ToContent()).ImageId, Is.EqualTo(imageId));
    }

    [Test]
    public void RemoveImage_ClearsImageId()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        question.ImageId = new string('b', 64);

        question.RemoveImageCommand.Execute(null);

        Assert.That(question.HasImage, Is.False);
        Assert.That(question.ImageId, Is.Null);
        Assert.That(question.ToContent().ImageId, Is.Null);
    }

    [Test]
    public void Undo_RestoresRemovedImageId()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        var imageId = new string('c', 64);
        question.ImageId = imageId;
        host.Editor.FlushPendingHistoryCheckpoint();

        question.RemoveImageCommand.Execute(null);
        host.Editor.FlushPendingHistoryCheckpoint();
        Assert.That(question.ImageId, Is.Null);

        host.Editor.UndoCommand.Execute(null);

        Assert.That(host.Editor.Questions[0], Is.SameAs(question));
        Assert.That(host.Editor.Questions[0].ImageId, Is.EqualTo(imageId));
    }

    [Test]
    public void UndoRedo_InPlaceEdit_PreservesQuestionAndChoiceIdentity()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        var first = question.Choices[0];
        var second = question.Choices[1];
        host.Editor.FlushPendingHistoryCheckpoint();

        question.Prompt = "Отредактированный текст";
        first.Text = "Alpha";
        host.Editor.FlushPendingHistoryCheckpoint();

        host.Editor.UndoCommand.Execute(null);

        Assert.That(host.Editor.Questions[0], Is.SameAs(question));
        Assert.That(question.Choices[0], Is.SameAs(first));
        Assert.That(question.Choices[1], Is.SameAs(second));
        Assert.That(question.Prompt, Is.EqualTo("Pick one"));
        Assert.That(first.Text, Is.EqualTo("A"));

        host.Editor.RedoCommand.Execute(null);

        Assert.That(host.Editor.Questions[0], Is.SameAs(question));
        Assert.That(question.Choices[0], Is.SameAs(first));
        Assert.That(question.Prompt, Is.EqualTo("Отредактированный текст"));
        Assert.That(first.Text, Is.EqualTo("Alpha"));
    }

    [Test]
    public void ApplyContent_SameImageId_LeavesImagePreviewUntouched()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        var imageId = new string('d', 64);
        question.ImageId = imageId;
        var previewBefore = question.ImagePreview;

        question.ApplyContent(question.ToContent() with { Prompt = "Changed prompt" });

        Assert.That(question.Prompt, Is.EqualTo("Changed prompt"));
        Assert.That(question.ImageId, Is.EqualTo(imageId));
        Assert.That(question.ImagePreview, Is.SameAs(previewBefore));
    }

    [Test]
    public void ApplyContent_DifferentImageId_ClearsImagePreview()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        question.ImageId = new string('e', 64);

        question.ApplyContent(question.ToContent() with { ImageId = null });

        Assert.That(question.ImageId, Is.Null);
        Assert.That(question.ImagePreview, Is.Null);
        Assert.That(question.HasImage, Is.False);
    }

    [Test]
    public void UndoRedo_QuestionTypeTransitions_RestoreChoicesAndAnswers()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        var originalChoiceIds = question.Choices.Select(choice => choice.Id).ToArray();
        var originalTexts = question.Choices.Select(choice => choice.Text).ToArray();
        var originalCorrect = question.Choices.Select(choice => choice.IsCorrect).ToArray();
        host.Editor.FlushPendingHistoryCheckpoint();

        question.Type = QuestionType.OpenText;
        question.AcceptedAnswer = "Париж";
        host.Editor.FlushPendingHistoryCheckpoint();
        Assert.That(question.Choices, Is.Empty);

        question.Type = QuestionType.Matching;
        host.Editor.FlushPendingHistoryCheckpoint();
        Assert.That(question.Type, Is.EqualTo(QuestionType.Matching));
        Assert.That(question.Choices, Has.Count.EqualTo(QuizLimits.MinMatchingPairs));

        question.Type = QuestionType.Order;
        host.Editor.FlushPendingHistoryCheckpoint();
        Assert.That(question.Type, Is.EqualTo(QuestionType.Order));
        Assert.That(question.Choices, Has.Count.GreaterThanOrEqualTo(QuizLimits.MinOrderSteps));

        host.Editor.UndoCommand.Execute(null);
        Assert.That(host.Editor.Questions[0], Is.SameAs(question));
        Assert.That(question.Type, Is.EqualTo(QuestionType.Matching));
        Assert.That(question.Choices, Has.Count.EqualTo(QuizLimits.MinMatchingPairs));
        Assert.That(question.Choices.All(choice => !choice.IsCorrect), Is.True);

        host.Editor.UndoCommand.Execute(null);
        Assert.That(question.Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(question.AcceptedAnswer, Is.EqualTo("Париж"));
        Assert.That(question.Choices, Is.Empty);

        host.Editor.UndoCommand.Execute(null);
        Assert.That(question.Type, Is.EqualTo(QuestionType.SingleChoice));
        Assert.That(question.AcceptedAnswer, Is.Empty);
        Assert.That(question.Choices.Select(choice => choice.Id), Is.EqualTo(originalChoiceIds));
        Assert.That(question.Choices.Select(choice => choice.Text), Is.EqualTo(originalTexts));
        Assert.That(question.Choices.Select(choice => choice.IsCorrect), Is.EqualTo(originalCorrect));

        host.Editor.RedoCommand.Execute(null);
        Assert.That(question.Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(question.AcceptedAnswer, Is.EqualTo("Париж"));
        Assert.That(question.Choices, Is.Empty);
    }

    [Test]
    public void UndoRedo_SingleChoiceCorrectSwap_LeavesExactlyOneChecked()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        var first = question.Choices[0];
        var second = question.Choices[1];
        Assert.That(first.IsCorrect, Is.True);
        host.Editor.FlushPendingHistoryCheckpoint();

        second.IsCorrect = true;
        host.Editor.FlushPendingHistoryCheckpoint();
        Assert.That(first.IsCorrect, Is.False);
        Assert.That(second.IsCorrect, Is.True);
        Assert.That(question.Choices.Count(choice => choice.IsCorrect), Is.EqualTo(1));

        host.Editor.UndoCommand.Execute(null);

        Assert.That(question.Choices[0], Is.SameAs(first));
        Assert.That(question.Choices[1], Is.SameAs(second));
        Assert.That(first.IsCorrect, Is.True);
        Assert.That(second.IsCorrect, Is.False);
        Assert.That(question.Choices.Count(choice => choice.IsCorrect), Is.EqualTo(1));

        host.Editor.RedoCommand.Execute(null);

        Assert.That(first.IsCorrect, Is.False);
        Assert.That(second.IsCorrect, Is.True);
        Assert.That(question.Choices.Count(choice => choice.IsCorrect), Is.EqualTo(1));
    }

    [Test]
    public void ApplyContent_PromptOnly_DoesNotToggleCorrectChoice()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        var first = question.Choices[0];
        var isCorrectChanges = 0;
        first.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ChoiceEditorViewModel.IsCorrect))
            {
                isCorrectChanges++;
            }
        };

        question.ApplyContent(question.ToContent() with { Prompt = "Changed prompt" });

        Assert.That(first.IsCorrect, Is.True);
        Assert.That(isCorrectChanges, Is.EqualTo(0));
    }

    [Test]
    public void ApplyContent_DoesNotMarkEditorDirty()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        Assert.That(host.Editor.IsDirty, Is.False);

        host.Editor.Questions[0].ApplyContent(
            host.Editor.Questions[0].ToContent() with
            {
                Prompt = "Changed prompt",
                AcceptedAnswer = "Париж"
            });

        Assert.That(host.Editor.IsDirty, Is.False);
        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo("Changed prompt"));
        Assert.That(host.Editor.Questions[0].AcceptedAnswer, Is.EqualTo("Париж"));
    }
}
