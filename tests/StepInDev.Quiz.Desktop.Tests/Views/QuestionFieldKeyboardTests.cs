using Avalonia.Input;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.Tests.Views;

[TestFixture]
public sealed class QuestionFieldKeyboardTests
{
    [Test]
    public void KeepArrowKeysInField_MarksUpAndDownHandled_SoWindowNavigationCannotStealFocus()
    {
        var up = new KeyEventArgs { Key = Key.Up, RoutedEvent = InputElement.KeyDownEvent };
        var down = new KeyEventArgs { Key = Key.Down, RoutedEvent = InputElement.KeyDownEvent };

        QuestionFieldKeyboard.KeepArrowKeysInField(up);
        QuestionFieldKeyboard.KeepArrowKeysInField(down);

        Assert.That(up.Handled, Is.True);
        Assert.That(down.Handled, Is.True);
    }

    [Test]
    public void KeepArrowKeysInField_LeavesOtherKeysUnhandled()
    {
        var left = new KeyEventArgs { Key = Key.Left, RoutedEvent = InputElement.KeyDownEvent };
        var enter = new KeyEventArgs { Key = Key.Enter, RoutedEvent = InputElement.KeyDownEvent };

        QuestionFieldKeyboard.KeepArrowKeysInField(left);
        QuestionFieldKeyboard.KeepArrowKeysInField(enter);

        Assert.That(left.Handled, Is.False);
        Assert.That(enter.Handled, Is.False);
    }
}
