using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Llm;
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

        var flyoutContent = (Control)((Flyout)addButton.Flyout).Content!;
        var flyoutTexts = flyoutContent.GetVisualDescendants().OfType<TextBlock>()
            .Select(block => block.Text)
            .ToList();
        Assert.That(flyoutTexts, Does.Contain("Только текстовые файлы (md, txt и др.)"));
        Assert.That(flyoutTexts.Any(text => text?.Contains("PDF", StringComparison.OrdinalIgnoreCase) == true), Is.False);
    }

    [AvaloniaTest]
    public void AddFilesAction_Click_RunsPickFilesAndClosesFlyout()
    {
        var pickFilesCalls = 0;
        var flyoutOpenDuringPick = true;
        Button? addButtonRef = null;
        using var host = new EditorTestHost();
        var viewModel = new GenerateQuizViewModel(host.Shell);
        viewModel.Materials.PickFilesAsync = () =>
        {
            pickFilesCalls++;
            flyoutOpenDuringPick = addButtonRef!.Flyout!.IsOpen;
            return Task.FromResult<IReadOnlyList<string>>([]);
        };
        var window = ShowQuizWindowWithOpenFlyout(viewModel, out var addButton);
        addButtonRef = addButton;

        ClickActionButton(window, addButton, "Добавить файл…");

        Assert.That(pickFilesCalls, Is.EqualTo(1));
        Assert.That(flyoutOpenDuringPick, Is.False);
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


    [AvaloniaTest]
    public async Task CreateVariant_DragOverChipsBar_HighlightsFrame_AndDropClearsIt()
    {
        using var host = new EditorTestHost();
        var viewModel = new CreateVariantViewModel(host.Shell, host.Seed.Id, "Дроби");
        var window = new CreateVariantWindow
        {
            Width = 640,
            Height = 360,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        var filePath = Path.Combine(folder.FullName, "lesson.txt");
        await File.WriteAllTextAsync(filePath, "text");
        try
        {
            var frame = window.FindControl<Border>("MaterialsFrame")!;
            var chipsBar = window.GetVisualDescendants().OfType<MaterialChipsBar>().Single();
            var bounds = chipsBar.Bounds;
            var point = chipsBar.TranslatePoint(new Point(bounds.Width / 2, bounds.Height / 2), window)!.Value;
            var item = await window.StorageProvider.TryGetFileFromPathAsync(new Uri(filePath));
            Assert.That(item, Is.Not.Null);
            var transfer = new DataTransfer();
            transfer.Add(DataTransferItem.CreateFile(item!));

            window.DragDrop(point, Avalonia.Input.Raw.RawDragEventType.DragEnter, transfer, DragDropEffects.Copy);
            Dispatcher.UIThread.RunJobs();
            Assert.That(frame.Classes.Contains("drag-over"), Is.True);

            window.DragDrop(point, Avalonia.Input.Raw.RawDragEventType.DragOver, transfer, DragDropEffects.Copy);
            Dispatcher.UIThread.RunJobs();
            Assert.That(frame.Classes.Contains("drag-over"), Is.True);

            // A DragLeave at an inside point simulates cancelling the drag
            // (e.g. Esc): the highlight must not stay stuck.
            window.DragDrop(point, Avalonia.Input.Raw.RawDragEventType.DragLeave, transfer, DragDropEffects.Copy);
            Dispatcher.UIThread.RunJobs();
            Assert.That(frame.Classes.Contains("drag-over"), Is.False);

            window.DragDrop(point, Avalonia.Input.Raw.RawDragEventType.DragEnter, transfer, DragDropEffects.Copy);
            window.DragDrop(point, Avalonia.Input.Raw.RawDragEventType.DragOver, transfer, DragDropEffects.Copy);
            Dispatcher.UIThread.RunJobs();
            Assert.That(frame.Classes.Contains("drag-over"), Is.True);

            window.DragDrop(point, Avalonia.Input.Raw.RawDragEventType.Drop, transfer, DragDropEffects.Copy);
            Dispatcher.UIThread.RunJobs();

            Assert.That(viewModel.Materials.SelectedMaterials, Does.Contain(MaterialSelection.File(filePath)));
            Assert.That(frame.Classes.Contains("drag-over"), Is.False);
        }
        finally
        {
            Directory.Delete(folder.FullName, recursive: true);
        }
    }

    [AvaloniaTest]
    public void CreateVariant_NoImageQuestions_HidesWarningAndEnablesCreate()
    {
        using var host = new EditorTestHost();
        var (window, viewModel) = ShowCreateVariantWindow(host, imageQuestionCount: 0, totalQuestionCount: 5);
        var warning = window.FindControl<Border>("ImageQuestionsWarning")!;

        Assert.That(warning.IsVisible, Is.False);
        Assert.That(WindowTextBlocks(window).Any(text => text?.Contains("PDF", StringComparison.OrdinalIgnoreCase) == true), Is.False);
        Assert.That(viewModel.CreateCommand.CanExecute(null), Is.True);
    }

    [AvaloniaTest]
    public void CreateVariant_PartialImageQuestions_ShowsWarningAndEnablesCreate()
    {
        using var host = new EditorTestHost();
        var (window, viewModel) = ShowCreateVariantWindow(host, imageQuestionCount: 2, totalQuestionCount: 5);
        var warning = window.FindControl<Border>("ImageQuestionsWarning")!;

        Assert.That(warning.IsVisible, Is.True);
        Assert.That(WarningText(warning), Is.EqualTo("2 вопроса с изображением перенесутся в новый вариант без изменений."));
        Assert.That(viewModel.CreateCommand.CanExecute(null), Is.True);
    }

    [AvaloniaTest]
    public void CreateVariant_AllImageQuestions_ShowsBlockingWarningAndDisablesCreate()
    {
        using var host = new EditorTestHost();
        var (window, viewModel) = ShowCreateVariantWindow(host, imageQuestionCount: 3, totalQuestionCount: 3);
        var warning = window.FindControl<Border>("ImageQuestionsWarning")!;

        Assert.That(warning.IsVisible, Is.True);
        Assert.That(WarningText(warning), Is.EqualTo("Все вопросы этого теста содержат изображение — создать вариант нельзя."));
        // Avalonia keeps Button.IsEnabled true for a command-bound button; the
        // disabled state comes from Command.CanExecute (see the greyed «Создать»
        // button in the all-images screenshot).
        Assert.That(FindCreateButton(window).Command, Is.SameAs(viewModel.CreateCommand));
        Assert.That(viewModel.CreateCommand.CanExecute(null), Is.False);
    }

    private static (CreateVariantWindow Window, CreateVariantViewModel ViewModel) ShowCreateVariantWindow(
        EditorTestHost host,
        int imageQuestionCount,
        int totalQuestionCount)
    {
        var viewModel = new CreateVariantViewModel(host.Shell, host.Seed.Id, "Дроби", imageQuestionCount, totalQuestionCount);
        var window = new CreateVariantWindow
        {
            Width = 640,
            Height = 400,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, viewModel);
    }

    private static Button FindCreateButton(Window window) =>
        window.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Content as string == "Создать");

    private static string? WarningText(Border warning) =>
        warning.GetVisualDescendants().OfType<TextBlock>().Single().Text;

    private static List<string?> WindowTextBlocks(Window window) =>
        window.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToList();

    [AvaloniaTest]
    public void ComposerFrameDragOver_RecolorsPromptAndFooter()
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

        var composer = window.GetVisualDescendants().OfType<PromptMaterialsComposer>().Single();
        var frame = composer.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("composer-frame"));
        var footer = composer.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("composer-footer"));
        var templateBorder = window.PromptBox.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Name == "PART_BorderElement");

        frame.Classes.Add("drag-over");
        Dispatcher.UIThread.RunJobs();

        Assert.That(window.PromptBox.Background, Is.SameAs(frame.Background));
        Assert.That(templateBorder.Background, Is.SameAs(frame.Background));
        Assert.That(footer.Background, Is.SameAs(frame.Background));
    }

    [AvaloniaTest]
    public void ComposerFrame_RendersStrokeOverlayAboveClippedContent()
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

        var composer = window.GetVisualDescendants().OfType<PromptMaterialsComposer>().Single();
        var frame = composer.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("composer-frame"));
        var content = composer.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("composer-content"));
        var stroke = composer.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("composer-frame-stroke"));
        var layers = ((Panel)frame.Child!).Children;

        Assert.That(frame.BorderThickness, Is.EqualTo(new Thickness(0)));
        Assert.That(frame.ClipToBounds, Is.False);
        Assert.That(content.ClipToBounds, Is.True);
        Assert.That(content.CornerRadius, Is.EqualTo(stroke.CornerRadius));
        Assert.That(stroke.IsHitTestVisible, Is.False);
        Assert.That(stroke.BorderThickness, Is.EqualTo(new Thickness(1)));
        Assert.That(stroke.BorderBrush, Is.SameAs(frame.BorderBrush));
        Assert.That(layers.IndexOf(stroke), Is.GreaterThan(layers.IndexOf(content)));
    }

    [AvaloniaTest]
    public void FlyoutBuiltInCheckBox_Click_TogglesPackAndKeepsFlyoutOpen()
    {
        using var host = new EditorTestHost();
        var viewModel = new GenerateQuizViewModel(host.Shell);
        var window = ShowQuizWindowWithOpenFlyout(viewModel, out var addButton);
        var flyout = (Flyout)addButton.Flyout!;
        var content = (Control)flyout.Content!;
        var checkBox = content.GetVisualDescendants().OfType<CheckBox>()
            .Single(box => box.GetVisualDescendants().OfType<TextBlock>()
                .Any(block => block.Text == "Программы по инф-ке РБ 2026/2027"));

        ClickCenter(window, checkBox);

        Assert.That(addButton.Flyout!.IsOpen, Is.True);
        Assert.That(viewModel.Materials.SelectedMaterials, Does.Contain(MaterialSelection.BuiltIn("programs-rb")));
        Assert.That(viewModel.Materials.SelectedChips, Has.Count.EqualTo(2));
    }

    [AvaloniaTest]
    public async Task GenerateQuiz_DropOnPromptBox_AddsChipAndClearsHighlight()
    {
        using var host = new EditorTestHost();
        var viewModel = new GenerateQuizViewModel(host.Shell);
        var window = new GenerateQuizWindow
        {
            Width = 680,
            Height = 640,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        var filePath = Path.Combine(folder.FullName, "lesson.txt");
        await File.WriteAllTextAsync(filePath, "text");
        try
        {
            var frame = window.GetVisualDescendants().OfType<PromptMaterialsComposer>().Single()
                .GetVisualDescendants().OfType<Border>()
                .Single(border => border.Classes.Contains("composer-frame"));
            var bounds = window.PromptBox.Bounds;
            var point = window.PromptBox.TranslatePoint(new Point(bounds.Width / 2, bounds.Height / 2), window)!.Value;
            var item = await window.StorageProvider.TryGetFileFromPathAsync(new Uri(filePath));
            Assert.That(item, Is.Not.Null);
            var transfer = new DataTransfer();
            transfer.Add(DataTransferItem.CreateFile(item!));

            window.DragDrop(point, Avalonia.Input.Raw.RawDragEventType.DragEnter, transfer, DragDropEffects.Copy);
            Dispatcher.UIThread.RunJobs();
            Assert.That(frame.Classes.Contains("drag-over"), Is.True);

            window.DragDrop(point, Avalonia.Input.Raw.RawDragEventType.Drop, transfer, DragDropEffects.Copy);
            Dispatcher.UIThread.RunJobs();

            Assert.That(viewModel.Materials.SelectedMaterials, Does.Contain(MaterialSelection.File(filePath)));
            Assert.That(frame.Classes.Contains("drag-over"), Is.False);
        }
        finally
        {
            Directory.Delete(folder.FullName, recursive: true);
        }
    }

    [AvaloniaTest]
    public void ManyChips_PromptBoxKeepsMinimumHeight()
    {
        using var host = new EditorTestHost();
        var viewModel = new GenerateQuizViewModel(host.Shell);
        viewModel.Materials.SetSelections(
            Enumerable.Range(0, 60).Select(i => MaterialSelection.File($"/missing/material-{i}.txt")).ToList());
        var window = new GenerateQuizWindow
        {
            Width = 680,
            Height = 640,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var footer = window.GetVisualDescendants().OfType<PromptMaterialsComposer>().Single()
            .GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("composer-footer"));

        Assert.That(window.PromptBox.Bounds.Height, Is.GreaterThanOrEqualTo(72));
        Assert.That(footer.Bounds.Height, Is.LessThanOrEqualTo(140));
    }
}
