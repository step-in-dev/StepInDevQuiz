using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class NumericUpDownAssistTests
{
    [AvaloniaTest]
    public void LostFocus_WhenCleared_RestoresEmptyValue()
    {
        var spin = new NumericUpDown
        {
            Value = 25,
            Minimum = 1,
            Maximum = 60,
            Increment = 1,
            Width = 120,
        };
        NumericUpDownAssist.SetEmptyValue(spin, 10);
        var other = new Button { Content = "next" };
        var window = new Window
        {
            Width = 400,
            Height = 200,
            Content = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { spin, other } },
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        spin.Focus();
        Dispatcher.UIThread.RunJobs();
        ClearSpinText(spin);

        other.Focus();
        Dispatcher.UIThread.RunJobs();
        UiPump.Until(() => spin.Value == 10 && !string.IsNullOrWhiteSpace(spin.Text), TimeSpan.FromSeconds(2));

        Assert.That(spin.Value, Is.EqualTo(10m));
        Assert.That(spin.Text, Is.EqualTo("10"));
    }

    [AvaloniaTest]
    public void LostFocus_WhenClearedWithoutEmptyValue_RestoresLastNonNull()
    {
        var spin = new NumericUpDown
        {
            Value = 40,
            Minimum = 0,
            Maximum = 100,
            Increment = 1,
            Width = 120,
        };
        var other = new Button { Content = "next" };
        var window = new Window
        {
            Width = 400,
            Height = 200,
            Content = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { spin, other } },
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        spin.Focus();
        Dispatcher.UIThread.RunJobs();
        ClearSpinText(spin);

        other.Focus();
        Dispatcher.UIThread.RunJobs();
        UiPump.Until(() => spin.Value == 40 && !string.IsNullOrWhiteSpace(spin.Text), TimeSpan.FromSeconds(2));

        Assert.That(spin.Value, Is.EqualTo(40m));
        Assert.That(spin.Text, Is.EqualTo("40"));
    }

    [AvaloniaTest]
    public void MidEditClear_WithBoundPort_AllowsTransientNull()
    {
        var shell = new MainViewModel { Port = 12345 };
        var (spin, _, window) = CreateBoundPortSpin(shell);

        window.Show();
        Dispatcher.UIThread.RunJobs();

        spin.Focus();
        Dispatcher.UIThread.RunJobs();
        ClearSpinText(spin);

        Assert.That(spin.Value, Is.Null);
        Assert.That(shell.Port, Is.Null);
    }

    [AvaloniaTest]
    public void LostFocus_WithBoundPort_RestoresEmptyValueOntoViewModel()
    {
        var shell = new MainViewModel { Port = 12345 };
        var (spin, other, window) = CreateBoundPortSpin(shell);

        window.Show();
        Dispatcher.UIThread.RunJobs();

        spin.Focus();
        Dispatcher.UIThread.RunJobs();
        ClearSpinText(spin);

        other.Focus();
        Dispatcher.UIThread.RunJobs();
        UiPump.Until(
            () => shell.Port == NumericUpDownAssist.DefaultPort
                && spin.Value == NumericUpDownAssist.DefaultPort
                && !string.IsNullOrWhiteSpace(spin.Text),
            TimeSpan.FromSeconds(2));

        Assert.That(shell.Port, Is.EqualTo(NumericUpDownAssist.DefaultPort));
        Assert.That(spin.Text, Is.EqualTo(NumericUpDownAssist.DefaultPort.ToString(System.Globalization.CultureInfo.CurrentCulture)));
    }

    [AvaloniaTest]
    public void LostFocus_WithBoundPoints_RestoresLastNonNullOntoViewModel()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var question = QuestionEditorViewModel.CreateNew(host.Editor);
        question.Points = 4;

        var spin = new NumericUpDown
        {
            DataContext = question,
            Minimum = 1,
            Maximum = 5,
            Increment = 1,
            Width = 120,
        };
        spin.Bind(NumericUpDown.ValueProperty, new Binding(nameof(QuestionEditorViewModel.Points)));
        var other = new Button { Content = "next" };
        var window = new Window
        {
            Width = 400,
            Height = 200,
            Content = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { spin, other } },
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.That(spin.Value, Is.EqualTo(4m));

        spin.Focus();
        Dispatcher.UIThread.RunJobs();
        ClearSpinText(spin);
        Assert.That(question.Points, Is.Null);

        other.Focus();
        Dispatcher.UIThread.RunJobs();
        UiPump.Until(
            () => question.Points == 4 && spin.Value == 4 && !string.IsNullOrWhiteSpace(spin.Text),
            TimeSpan.FromSeconds(2));

        Assert.That(question.ToContent().Points, Is.EqualTo(4));
        Assert.That(spin.Text, Is.EqualTo("4"));
    }

    private static (NumericUpDown Spin, Button Other, Window Window) CreateBoundPortSpin(MainViewModel shell)
    {
        var spin = new NumericUpDown
        {
            DataContext = shell,
            Minimum = 1,
            Maximum = 65535,
            Increment = 1,
            Width = 140,
        };
        NumericUpDownAssist.SetEmptyValue(spin, NumericUpDownAssist.DefaultPort);
        spin.Bind(NumericUpDown.ValueProperty, new Binding(nameof(MainViewModel.Port)));
        var other = new Button { Content = "next" };
        var window = new Window
        {
            Width = 400,
            Height = 200,
            Content = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { spin, other } },
        };
        return (spin, other, window);
    }

    private static void ClearSpinText(NumericUpDown spin)
    {
        var textBox = spin.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
        Assert.That(textBox, Is.Not.Null, "NumericUpDown text box should be materialized");
        textBox!.Text = string.Empty;
        Dispatcher.UIThread.RunJobs();
        Assert.That(spin.Value, Is.Null);
    }
}
