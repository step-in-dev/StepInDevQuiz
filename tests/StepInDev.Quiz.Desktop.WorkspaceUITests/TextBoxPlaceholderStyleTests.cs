using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class TextBoxPlaceholderStyleTests
{
    [AvaloniaTest]
    public void TextBox_PlaceholderUsesDarkerAppOpacity()
    {
        var textBox = new TextBox { PlaceholderText = "Подсказка" };
        var window = new Window
        {
            Width = 320,
            Height = 120,
            Content = textBox
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var placeholder = textBox.GetVisualDescendants()
            .OfType<TextBlock>()
            .Single(block => block.IsVisible && block.Text == "Подсказка");

        Assert.That(placeholder.Opacity, Is.EqualTo(0.78).Within(0.001));
        window.Close();
    }
}
