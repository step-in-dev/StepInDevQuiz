using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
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

    [AvaloniaTest]
    public void AddFilesAction_Click_RunsPickFilesAndClosesFlyout()
    {
        var pickFilesCalls = 0;
        using var host = new EditorTestHost();
        var viewModel = new GenerateQuizViewModel(host.Shell);
        viewModel.Materials.PickFilesAsync = () =>
        {
            pickFilesCalls++;
            return Task.FromResult<IReadOnlyList<string>>([]);
        };
        var window = ShowQuizWindowWithOpenFlyout(viewModel, out var addButton);

        ClickActionButton(window, addButton, "Добавить файл…");

        Assert.That(pickFilesCalls, Is.EqualTo(1));
        Assert.That(addButton.Flyout!.IsOpen, Is.False);
    }

    [AvaloniaTest]
    public void AddFolderAction_Click_RunsPickFolderAndClosesFlyout()
    {
        var pickFolderCalls = 0;
        using var host = new EditorTestHost();
        var viewModel = new GenerateQuizViewModel(host.Shell);
        viewModel.Materials.PickFolderAsync = () =>
        {
            pickFolderCalls++;
            return Task.FromResult<string?>(null);
        };
        var window = ShowQuizWindowWithOpenFlyout(viewModel, out var addButton);

        ClickActionButton(window, addButton, "Добавить папку…");

        Assert.That(pickFolderCalls, Is.EqualTo(1));
        Assert.That(addButton.Flyout!.IsOpen, Is.False);
    }

    private static GenerateQuizWindow ShowQuizWindowWithOpenFlyout(
        GenerateQuizViewModel viewModel,
        out Button addButton)
    {
        var window = new GenerateQuizWindow
        {
            Width = 680,
            Height = 640,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var chipsBar = window.GetVisualDescendants().OfType<MaterialChipsBar>().Single();
        addButton = chipsBar.FindControl<Button>("AddButton")!;
        ClickCenter(window, addButton);
        Assert.That(addButton.Flyout!.IsOpen, Is.True);
        return window;
    }

    private static void ClickActionButton(GenerateQuizWindow window, Button addButton, string text)
    {
        var flyout = (Flyout)addButton.Flyout!;
        var content = (Control)flyout.Content!;
        var actionButton = content.GetVisualDescendants().OfType<Button>()
            .Single(button => button.GetVisualDescendants().OfType<TextBlock>()
                .Any(block => block.Text == text));
        ClickCenter(window, actionButton);
    }

    private static void ClickCenter(Window window, Control control)
    {
        var bounds = control.Bounds;
        var point = control.TranslatePoint(new Point(bounds.Width / 2, bounds.Height / 2), window)!.Value;
        window.MouseDown(point, Avalonia.Input.MouseButton.Left);
        window.MouseUp(point, Avalonia.Input.MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

}
