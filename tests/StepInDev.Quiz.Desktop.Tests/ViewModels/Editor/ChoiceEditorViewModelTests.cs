using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class ChoiceEditorViewModelTests
{
    [Test]
    public void SingleChoice_SelectingCorrect_ClearsOthers()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        var first = question.Choices[0];
        var second = question.Choices[1];

        Assert.That(first.IsCorrect, Is.True);
        Assert.That(second.IsCorrect, Is.False);

        second.IsCorrect = true;

        Assert.That(second.IsCorrect, Is.True);
        Assert.That(first.IsCorrect, Is.False);
        Assert.That(host.Editor.IsDirty, Is.True);
    }

    [Test]
    public void MultipleChoice_AllowsMultipleCorrect()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        question.Type = QuestionType.MultipleChoice;

        question.Choices[0].IsCorrect = true;
        question.Choices[1].IsCorrect = true;

        Assert.That(question.Choices.Count(c => c.IsCorrect), Is.EqualTo(2));
    }

    [Test]
    public void Matching_UsesTermPlaceholder()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        question.Type = QuestionType.Matching;

        Assert.That(question.Choices[0].TextPlaceholder, Is.EqualTo("Термин"));
        Assert.That(question.Choices[0].RadioGroupName, Is.EqualTo(question.Choices[0].Id.ToString("N")));
    }
}
