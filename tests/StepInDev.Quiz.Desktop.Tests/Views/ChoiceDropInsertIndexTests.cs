using Avalonia;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.Tests.Views;

[TestFixture]
public sealed class ChoiceDropInsertIndexTests
{
    [Test]
    public void TryResolve_EmptySlots_ReturnsFalse()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];

        var ok = ChoiceDropInsertIndex.TryResolve(
            [],
            positionY: 10,
            question,
            out var insertIndex);

        Assert.That(ok, Is.False);
        Assert.That(insertIndex, Is.EqualTo(0));
    }

    [Test]
    public void TryResolve_AboveFirst_InsertsAtZero()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        var slots = TwoStackedSlots(question);

        var ok = ChoiceDropInsertIndex.TryResolve(slots, positionY: 5, question, out var insertIndex);

        Assert.That(ok, Is.True);
        Assert.That(insertIndex, Is.EqualTo(0));
    }

    [Test]
    public void TryResolve_UpperHalfOfMiddle_InsertsAtThatIndex()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        var slots = TwoStackedSlots(question);

        // Second slot: Y=40..80; upper half → index 1
        var ok = ChoiceDropInsertIndex.TryResolve(slots, positionY: 50, question, out var insertIndex);

        Assert.That(ok, Is.True);
        Assert.That(insertIndex, Is.EqualTo(1));
    }

    [Test]
    public void TryResolve_LowerHalfOfMiddle_InsertsAfterThatIndex()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        var slots = TwoStackedSlots(question);

        // Second slot: Y=40..80; lower half → index 2
        var ok = ChoiceDropInsertIndex.TryResolve(slots, positionY: 70, question, out var insertIndex);

        Assert.That(ok, Is.True);
        Assert.That(insertIndex, Is.EqualTo(2));
    }

    [Test]
    public void TryResolve_BelowLast_Appends()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = host.Editor.Questions[0];
        var slots = TwoStackedSlots(question);

        var ok = ChoiceDropInsertIndex.TryResolve(slots, positionY: 100, question, out var insertIndex);

        Assert.That(ok, Is.True);
        Assert.That(insertIndex, Is.EqualTo(question.Choices.Count));
    }

    private static List<(ChoiceEditorViewModel Choice, Rect Bounds)> TwoStackedSlots(
        QuestionEditorViewModel question)
    {
        Assert.That(question.Choices, Has.Count.EqualTo(2));
        return
        [
            (question.Choices[0], new Rect(0, 0, 100, 40)),
            (question.Choices[1], new Rect(0, 40, 100, 40)),
        ];
    }
}
