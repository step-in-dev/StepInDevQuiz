using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class QuestionFieldFocusTests
{
    [AvaloniaTest]
    public void UpOnFirstLine_WithSettingsMenu_KeepsFocusInPromptBox()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(prompt: "Первая строка\nВторая строка"));

        var settings = new MenuItem { Header = "Настройки" };
        settings.Items.Add(new MenuItem { Header = "Пункт" });

        var editor = new QuizEditorView { DataContext = host.Editor };
        var window = new Window
        {
            Width = 960,
            Height = 720,
            Content = new DockPanel
            {
                LastChildFill = true,
                Children =
                {
                    new Menu { [DockPanel.DockProperty] = Dock.Top, Items = { settings } },
                    editor,
                },
            },
        };
        // Default Avalonia XY focus is gamepad/remote only; enable keyboard so Up can
        // leave PromptBox (e.g. to the type ComboBox) when the key is left unhandled.
        XYFocus.SetNavigationModes(window, XYFocusNavigationModes.Enabled);

        window.Show();
        Dispatcher.UIThread.RunJobs();

        var prompt = editor.GetVisualDescendants()
            .OfType<TextBox>()
            .FirstOrDefault(box => box.Name == "PromptBox");
        Assert.That(prompt, Is.Not.Null, "PromptBox should be materialized after Show()");

        prompt!.Focus();
        prompt.CaretIndex = 0;

        window.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.None);

        var focused = TopLevel.GetTopLevel(prompt)?.FocusManager?.GetFocusedElement();
        Assert.That(focused, Is.SameAs(prompt));
    }
}
