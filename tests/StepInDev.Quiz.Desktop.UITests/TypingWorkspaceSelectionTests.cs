using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class TypingWorkspaceSelectionTests
{
    [AvaloniaTest]
    public async Task ClickingAcrossCustomAndBuiltInLists_KeepsTheSelectedRow()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Кот",
            TypingLanguage.Ru,
            "Кот сидит на окне.",
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        host.TypingTexts.Seed(details);
        await host.Shell.TypingWorkspace.LoadAsync();

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var workspace = host.Shell.TypingWorkspace;

        ClickRow(window, "Кот");
        await WaitForEditor(workspace, builtIn: false);
        Assert.That(workspace.SelectedNode, Is.InstanceOf<TypingCustomTextNodeViewModel>());
        Assert.That(workspace.IsCustomTextSelected, Is.True);

        ClickRow(window, "Дом и двор");
        await WaitForEditor(workspace, builtIn: true);
        Assert.That(workspace.SelectedNode, Is.InstanceOf<TypingBuiltInTextNodeViewModel>());
        Assert.That(workspace.IsBuiltInTextSelected, Is.True);
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        var builtInEditor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        Assert.That(builtInEditor.IsBuiltIn, Is.True);

        ClickRow(window, "Кот");
        await WaitForEditor(workspace, builtIn: false);
        Assert.That(workspace.SelectedNode, Is.InstanceOf<TypingCustomTextNodeViewModel>());
        Assert.That(workspace.IsCustomTextSelected, Is.True);
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        var customEditor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        Assert.That(customEditor.IsBuiltIn, Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-cross-list-selection"));
    }

    [AvaloniaTest]
    public async Task ClickingALibraryHeader_KeepsTheOpenTextSelected()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var workspace = host.Shell.TypingWorkspace;

        ClickRow(window, "Дом и двор");
        await WaitForEditor(workspace, builtIn: true);
        Assert.That(workspace.IsBuiltInTextSelected, Is.True);

        ClickRow(window, "Встроенные");
        Dispatcher.UIThread.RunJobs();
        window.MouseMove(new Point(8, 8));
        Dispatcher.UIThread.RunJobs();

        Assert.That(workspace.SelectedNode, Is.InstanceOf<TypingBuiltInTextNodeViewModel>());
        Assert.That(workspace.IsBuiltInTextSelected, Is.True);
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        Assert.That(editor.IsBuiltIn, Is.True);
        Assert.That(editor.Title, Is.EqualTo("Дом и двор"));
        var builtInList = window.GetVisualDescendants().OfType<ListBox>().Single(list => list.Name == "BuiltInList");
        Assert.That(builtInList.SelectedItem, Is.SameAs(workspace.SelectedNode));
        Assert.That(
            builtInList.GetVisualDescendants().OfType<ListBoxItem>().Single(item => item.IsSelected)
                .GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == "Дом и двор"),
            Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-header-click-keeps-selection"));
    }

    private static void ClickRow(Window window, string title)
    {
        var row = window.GetVisualDescendants()
            .OfType<ListBoxItem>()
            .First(item => item.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == title));
        var center = new Point(Math.Max(row.Bounds.Width / 2, 8), Math.Max(row.Bounds.Height / 2, 8));
        var clickInWindow = row.TranslatePoint(center, window)
            ?? throw new AssertionException("Строка списка должна быть на окне.");
        window.MouseMove(clickInWindow);
        window.MouseDown(clickInWindow, MouseButton.Left);
        window.MouseUp(clickInWindow, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task WaitForEditor(TypingWorkspaceViewModel workspace, bool builtIn)
    {
        for (var i = 0; i < 40; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (workspace.SelectedRightPane is TypingTextEditorViewModel editor && editor.IsBuiltIn == builtIn)
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail("Редактор текста не открылся.");
    }
}
