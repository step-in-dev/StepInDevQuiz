using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class TextPromptWindowTests
{
    [AvaloniaTest]
    public void InputBox_AppliesMaxLengthWhenSet()
    {
        var prompt = new TextPromptWindow
        {
            Message = "ФИО",
            MaxLength = QuizAttemptLimits.FullNameMaxLength
        };

        var input = ShowAndGetInputBox(prompt);

        Assert.That(input.MaxLength, Is.EqualTo(QuizAttemptLimits.FullNameMaxLength));
    }

    [AvaloniaTest]
    public void InputBox_IsUnlimitedByDefault()
    {
        var prompt = new TextPromptWindow { Message = "Название" };

        var input = ShowAndGetInputBox(prompt);

        Assert.That(input.MaxLength, Is.Zero);
    }

    private static TextBox ShowAndGetInputBox(TextPromptWindow prompt)
    {
        prompt.Show();
        Dispatcher.UIThread.RunJobs();
        var input = prompt.FindControl<TextBox>("InputBox")
            ?? throw new AssertionException("InputBox should be present");
        prompt.Close();
        return input;
    }
}
