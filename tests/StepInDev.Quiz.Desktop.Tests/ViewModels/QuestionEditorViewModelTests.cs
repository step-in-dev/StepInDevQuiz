using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuestionEditorViewModelTests
{
    [Test]
    public void CreateNew_StartsAsSingleChoiceWithTwoChoices()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.EmptyQuiz());

        var question = QuestionEditorViewModel.CreateNew(host.Editor);

        Assert.That(question.Type, Is.EqualTo(QuestionType.SingleChoice));
        Assert.That(question.Choices, Has.Count.EqualTo(2));
        Assert.That(question.IsChoiceQuestion, Is.True);
        Assert.That(question.Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
    }

    [Test]
    public void ToDraft_PreservesPoints()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.EmptyQuiz());
        var question = QuestionEditorViewModel.CreateNew(host.Editor);
        question.Points = 5;

        var draft = question.ToDraft();

        Assert.That(draft.Points, Is.EqualTo(5));
    }

    [Test]
    public void ToDraft_AfterClearedPoints_KeepsLastCommittedValue()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.EmptyQuiz());
        var question = QuestionEditorViewModel.CreateNew(host.Editor);
        question.Points = 4;
        question.Points = null;

        var draft = question.ToDraft();

        Assert.That(draft.Points, Is.EqualTo(4));
        Assert.That(question.Points, Is.Null);
    }

    [Test]
    public void FromDraft_MultipleChoice_KeepsAllCorrectAnswers()
    {
        var draft = new QuizDraft(
            Guid.NewGuid(),
            "Multi",
            "AAAA2B",
            QuizDraftFixtures.CreatedAt,
            QuizDraftFixtures.CreatedAt,
            [
                new QuestionDraft(
                    Guid.NewGuid(),
                    "Which print True?",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    [
                        new ChoiceDraft(Guid.NewGuid(), "abc == abc", true),
                        new ChoiceDraft(Guid.NewGuid(), "lo in Hello", true),
                        new ChoiceDraft(Guid.NewGuid(), "xyz in Hello", false),
                        new ChoiceDraft(Guid.NewGuid(), "abc > xyz", false)
                    ])
            ]);

        using var host = new EditorTestHost(draft);
        var question = host.Editor.Questions[0];

        Assert.That(question.Type, Is.EqualTo(QuestionType.MultipleChoice));
        Assert.That(question.Choices.Select(choice => choice.IsCorrect), Is.EqualTo([true, true, false, false]));
    }

    [Test]
    public void Type_OpenText_ClearsChoices()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];

        question.Type = QuestionType.OpenText;

        Assert.That(question.Choices, Is.Empty);
        Assert.That(question.IsOpenText, Is.True);
        Assert.That(question.HasChoices, Is.False);
    }

    [Test]
    public void Type_Order_EnsuresAtLeastThreeSteps()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.SingleChoiceQuiz());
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
            .Select(i => new ChoiceDraft(Guid.NewGuid(), $"T{i}", false, $"M{i}"))
            .ToList();
        var draft = new QuizDraft(
            Guid.NewGuid(),
            "Matching",
            "AAAA2B",
            QuizDraftFixtures.CreatedAt,
            QuizDraftFixtures.CreatedAt,
            [
                new QuestionDraft(
                    Guid.NewGuid(),
                    "Match",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    choices)
            ]);

        using var host = new EditorTestHost(draft);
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
        using var host = new EditorTestHost(QuizDraftFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];

        question.Type = QuestionType.Matching;

        Assert.That(question.Choices, Has.Count.EqualTo(3));
        Assert.That(question.CanAddMatchingPair, Is.True);
        Assert.That(question.TextColumnSpan, Is.EqualTo(1));
    }

    [Test]
    public void Type_MatchingAtCap_ToSingleChoice_ReenablesAddChoice()
    {
        var choices = Enumerable.Range(0, QuizLimits.MaxMatchingPairs)
            .Select(i => new ChoiceDraft(Guid.NewGuid(), $"T{i}", false, $"M{i}"))
            .ToList();
        var draft = new QuizDraft(
            Guid.NewGuid(),
            "Matching",
            "AAAA2B",
            QuizDraftFixtures.CreatedAt,
            QuizDraftFixtures.CreatedAt,
            [
                new QuestionDraft(
                    Guid.NewGuid(),
                    "Match",
                    QuestionType.Matching,
                    string.Empty,
                    choices)
            ]);

        using var host = new EditorTestHost(draft);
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
        using var host = new EditorTestHost(QuizDraftFixtures.SingleChoiceQuiz());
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
        using var host = new EditorTestHost(QuizDraftFixtures.SingleChoiceQuiz());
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
        using var host = new EditorTestHost(QuizDraftFixtures.SingleChoiceQuiz());

        host.Editor.Questions[0].Prompt = "Updated prompt";

        Assert.That(host.Editor.IsDirty, Is.True);
    }
}
