using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class MaterialChipsBarTests
{
    [AvaloniaTest]
    public void AddButton_Click_OpensFlyoutWithBuiltInOptions()
    {
        using var host = new EditorTestHost();
        var window = new GenerateQuizWindow
        {
            Width = 680,
            Height = 640,
            DataContext = new GenerateQuizViewModel(host.Shell)
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var chipsBar = window.GetVisualDescendants().OfType<MaterialChipsBar>().Single();
        var addButton = chipsBar.FindControl<Button>("AddButton");
        Assert.That(addButton, Is.Not.Null);

        var bounds = addButton!.Bounds;
        var point = addButton.TranslatePoint(new Point(bounds.Width / 2, bounds.Height / 2), window)!.Value;
        window.MouseDown(point, Avalonia.Input.MouseButton.Left);
        window.MouseUp(point, Avalonia.Input.MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.That(addButton.Flyout, Is.Not.Null);
        Assert.That(addButton.Flyout!.IsOpen, Is.True);
        var checkBoxes = addButton.Flyout is Flyout flyout && flyout.Content is Control content
            ? content.GetVisualDescendants().OfType<CheckBox>().ToList()
            : [];
        Assert.That(checkBoxes, Has.Count.EqualTo(2));
    }
}
