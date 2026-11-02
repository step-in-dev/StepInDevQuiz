using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.UITests.Support;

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

    private static void ClearSpinText(NumericUpDown spin)
    {
        var textBox = spin.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
        Assert.That(textBox, Is.Not.Null, "NumericUpDown text box should be materialized");
        textBox!.Text = string.Empty;
        Dispatcher.UIThread.RunJobs();
        Assert.That(spin.Value, Is.Null);
    }
}
