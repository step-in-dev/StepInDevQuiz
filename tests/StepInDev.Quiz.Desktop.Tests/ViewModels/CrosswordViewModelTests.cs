using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class CrosswordViewModelTests
{
    [Test]
    public async Task Save_CreatesInTargetFolderAndCloses()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        var closed = false;
        var viewModel = new CrosswordViewModel(host.Shell, folderId, () => new Random(42))
        {
            Title = "Информатика",
            InputText = "КОТ — животное",
            CloseRequested = () => closed = true
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.True);

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.That(viewModel.SavedId, Is.Not.Null);
        Assert.That(host.CrosswordService.LastCreatedFolderId, Is.EqualTo(folderId));
        Assert.That(host.CrosswordService.Items[viewModel.SavedId!.Value].Title, Is.EqualTo("Информатика"));
        Assert.That(closed, Is.True);
    }

    [Test]
    public void Status_HiddenUntilGenerateThenClearedOnEdit()
    {
        var viewModel = new CrosswordViewModel(() => new Random(42))
        {
            InputText = "КОТ — животное\nТОК — электричество"
        };

        Assert.That(viewModel.HasStatus, Is.False);

        viewModel.GenerateCommand.Execute(null);

        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
        Assert.That(viewModel.HasStatus, Is.True);
        Assert.That(viewModel.Status, Does.Contain("Размещено"));

        viewModel.InputText += "\nМИР — планета";

        Assert.That(viewModel.HasStatus, Is.False);
        Assert.That(viewModel.Status, Is.Empty);
    }

    [Test]
    public void GenerateCluesCommand_DisabledUntilWordWithoutClue()
    {
        var viewModel = new CrosswordViewModel(() => new Random(42));

        Assert.That(viewModel.GenerateCluesCommand.CanExecute(null), Is.False);

        viewModel.InputText = "кот — животное";
        Assert.That(viewModel.GenerateCluesCommand.CanExecute(null), Is.False);

        viewModel.InputText = "процессор";
        Assert.That(viewModel.GenerateCluesCommand.CanExecute(null), Is.True);
    }

    [Test]
    public async Task GenerateClues_InvalidWord_ShowsStatusWithoutOpeningDialog()
    {
        var opened = 0;
        var viewModel = new CrosswordViewModel(() => new Random(42))
        {
            InputText = "белый кот",
            ShowGenerateCluesDialogAsync = (_, _) =>
            {
                opened++;
                return Task.FromResult<GeneratedCrosswordWords?>(null);
            }
        };

        await viewModel.GenerateCluesCommand.ExecuteAsync(null);

        Assert.That(opened, Is.EqualTo(0));
        Assert.That(viewModel.IsStatusError, Is.True);
        Assert.That(viewModel.Status, Does.Contain("одним словом без пробелов"));
        Assert.That(viewModel.InputText, Is.EqualTo("белый кот"));
    }

    [Test]
    public async Task GenerateWordsAndClues_ReplacesTextAndDefaultTitleThenLayouts()
    {
        var viewModel = new CrosswordViewModel(() => new Random(42))
        {
            Title = "Кроссворд",
            InputText = "старое — описание",
            ShowGenerateWordsDialogAsync = hasExisting =>
            {
                Assert.That(hasExisting, Is.True);
                return Task.FromResult<GeneratedCrosswordWords?>(
                    new GeneratedCrosswordWords(
                        "Информатика",
                        [
                            new CrosswordEntry("КОТ", "животное"),
                            new CrosswordEntry("ТОК", "электричество")
                        ]));
            }
        };

        await viewModel.GenerateWordsAndCluesCommand.ExecuteAsync(null);

        Assert.That(viewModel.Title, Is.EqualTo("Информатика"));
        Assert.That(viewModel.InputText, Does.Contain("КОТ — животное"));
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
    }

    [Test]
    public async Task GenerateWordsAndClues_KeepsCustomTitle()
    {
        var viewModel = new CrosswordViewModel(() => new Random(42))
        {
            Title = "Мой кроссворд",
            ShowGenerateWordsDialogAsync = _ =>
                Task.FromResult<GeneratedCrosswordWords?>(
                    new GeneratedCrosswordWords(
                        "Информатика",
                        [
                            new CrosswordEntry("КОТ", "животное"),
                            new CrosswordEntry("ТОК", "электричество")
                        ]))
        };

        await viewModel.GenerateWordsAndCluesCommand.ExecuteAsync(null);

        Assert.That(viewModel.Title, Is.EqualTo("Мой кроссворд"));
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
    }

    [Test]
    public async Task GenerateClues_MergesWithoutChangingTitle()
    {
        var viewModel = new CrosswordViewModel(() => new Random(42))
        {
            Title = "Кроссворд",
            InputText = "кот — животное\nток",
            ShowGenerateCluesDialogAsync = (words, filled) =>
            {
                Assert.That(words, Has.Count.EqualTo(1));
                Assert.That(words[0], Is.EqualTo("ТОК"));
                Assert.That(filled, Has.Count.EqualTo(1));
                return Task.FromResult<GeneratedCrosswordWords?>(
                    new GeneratedCrosswordWords(
                        "Не должно примениться",
                        [new CrosswordEntry("ТОК", "электричество")]));
            }
        };

        await viewModel.GenerateCluesCommand.ExecuteAsync(null);

        Assert.That(viewModel.Title, Is.EqualTo("Кроссворд"));
        Assert.That(viewModel.InputText, Does.Contain("кот — животное"));
        Assert.That(viewModel.InputText, Does.Contain("ТОК — электричество"));
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
    }

    [Test]
    public async Task GenerateClues_Cancel_LeavesTextIntact()
    {
        var viewModel = new CrosswordViewModel(() => new Random(42))
        {
            Title = "Кроссворд",
            InputText = "процессор",
            ShowGenerateCluesDialogAsync = (_, _) => Task.FromResult<GeneratedCrosswordWords?>(null)
        };

        await viewModel.GenerateCluesCommand.ExecuteAsync(null);

        Assert.That(viewModel.InputText, Is.EqualTo("процессор"));
        Assert.That(viewModel.Title, Is.EqualTo("Кроссворд"));
        Assert.That(viewModel.HasLayout, Is.False);
    }

    [Test]
    public async Task GenerateWordsAndClues_Cancel_LeavesTextIntact()
    {
        var viewModel = new CrosswordViewModel(() => new Random(42))
        {
            Title = "Кроссворд",
            InputText = "старое — описание",
            ShowGenerateWordsDialogAsync = _ => Task.FromResult<GeneratedCrosswordWords?>(null)
        };

        await viewModel.GenerateWordsAndCluesCommand.ExecuteAsync(null);

        Assert.That(viewModel.InputText, Is.EqualTo("старое — описание"));
        Assert.That(viewModel.Title, Is.EqualTo("Кроссворд"));
        Assert.That(viewModel.HasLayout, Is.False);
    }

    [Test]
    public void Save_WithoutLayout_IsDisabled()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(1));

        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.False);
    }
}
