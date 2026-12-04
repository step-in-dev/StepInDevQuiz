using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Desktop.TestSupport;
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
    public void Status_AddingWord_AsksToGenerate()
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

        Assert.That(viewModel.HasLayout, Is.False);
        Assert.That(viewModel.Status, Is.EqualTo(CrosswordViewModel.WordsChangedStatus));
        Assert.That(viewModel.IsStatusError, Is.False);
        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void GenerateCommand_DisabledWhenEmpty_HasNoStatusError()
    {
        var viewModel = new CrosswordViewModel(() => new Random(42));

        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.HasStatus, Is.False);
        Assert.That(viewModel.IsStatusError, Is.False);
    }

    [Test]
    public void GenerateCommand_DisabledOnParseError_ShowsStatusWithoutLayout()
    {
        var viewModel = new CrosswordViewModel(() => new Random(42))
        {
            InputText = "КОТ животное"
        };

        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.IsStatusError, Is.True);
        Assert.That(viewModel.Status, Does.Contain("нет описания"));
        Assert.That(viewModel.HasLayout, Is.False);
    }

    [Test]
    public void GenerateCommand_EnabledForValidInput()
    {
        var viewModel = new CrosswordViewModel(() => new Random(42))
        {
            InputText = "КОТ — животное"
        };

        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.True);
        Assert.That(viewModel.HasStatus, Is.False);
        Assert.That(viewModel.IsStatusError, Is.False);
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

        Assert.That(viewModel.GenerateCluesCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.IsStatusError, Is.True);
        Assert.That(viewModel.Status, Does.Contain("нет описания"));

        await viewModel.GenerateCluesCommand.ExecuteAsync(null);

        Assert.That(opened, Is.EqualTo(0));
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
        Assert.That(viewModel.InputText, Is.EqualTo("кот — животное\nТОК — электричество"));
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

    [Test]
    public void ClueOnlyEdit_KeepsLayoutAndSave()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42))
        {
            InputText = "КОТ — животное\nТОК — электричество"
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
        var cells = viewModel.Cells.Select(cell => cell.LetterText).ToList();

        viewModel.InputText = "КОТ — домашнее животное\nТОК — электричество";

        Assert.That(viewModel.HasLayout, Is.True);
        Assert.That(viewModel.InputMatchesLayout, Is.True);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.True);
        Assert.That(viewModel.ExportDocxCommand.CanExecute(null), Is.True);
        Assert.That(viewModel.IsStatusError, Is.False);
        Assert.That(viewModel.Status, Is.Empty);
        Assert.That(viewModel.Cells.Select(cell => cell.LetterText).ToList(), Is.EqualTo(cells));
    }

    [Test]
    public async Task ReorderingWords_KeepsLayout()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42))
        {
            InputText = "КОТ — животное\nТОК — электричество"
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);

        viewModel.InputText = "ТОК — электричество\nКОТ — животное";

        Assert.That(viewModel.HasLayout, Is.True);
        Assert.That(viewModel.InputMatchesLayout, Is.True);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.True);

        await viewModel.SaveCommand.ExecuteAsync(null);
        var saved = host.CrosswordService.Items[viewModel.SavedId!.Value];
        Assert.That(saved.Layout.EntryOrder, Is.EqualTo(CrosswordFixtures.TokThenKot));
        Assert.That(
            CrosswordInputParser.FormatLayout(saved.Layout),
            Is.EqualTo("ТОК — электричество" + Environment.NewLine + "КОТ — животное"));
    }

    [Test]
    public async Task Save_ThenReopen_KeepsTypedOrderWhenItDiffersFromAcrossThenDown()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(3))
        {
            Title = "Кроссворд",
            InputText = "ТОК — электричество\nКОТ — животное"
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
        Assert.That(viewModel.InputMatchesLayout, Is.True, () => viewModel.Status);
        Assert.That(viewModel.InputText, Is.EqualTo("ТОК — электричество\nКОТ — животное"));

        await viewModel.SaveCommand.ExecuteAsync(null);
        var saved = host.CrosswordService.Items[viewModel.SavedId!.Value];
        Assert.That(saved.Layout.EntryOrder, Is.EqualTo(CrosswordFixtures.TokThenKot));
        var acrossThenDown = saved.Layout.Across.Select(placement => placement.Answer)
            .Concat(saved.Layout.Down.Select(placement => placement.Answer))
            .ToList();
        Assert.That(acrossThenDown, Is.Not.EqualTo(saved.Layout.EntryOrder));

        var reopened = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42), saved);
        Assert.That(
            reopened.InputText,
            Is.EqualTo("ТОК — электричество" + Environment.NewLine + "КОТ — животное"));
    }

    [Test]
    public void AddingWord_ClearsLayoutAndDisablesSave()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42))
        {
            InputText = "КОТ — животное"
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);

        viewModel.InputText += "\nТОК — электричество";

        Assert.That(viewModel.HasLayout, Is.False);
        Assert.That(viewModel.InputMatchesLayout, Is.False);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.Status, Is.EqualTo(CrosswordViewModel.WordsChangedStatus));
    }

    [Test]
    public void RemovingWord_ClearsLayoutAndDisablesSave()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42))
        {
            InputText = "КОТ — животное\nТОК — электричество"
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);

        viewModel.InputText = "КОТ — животное";

        Assert.That(viewModel.HasLayout, Is.False);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.Status, Is.EqualTo(CrosswordViewModel.WordsChangedStatus));
    }

    [Test]
    public void RenamingWord_ClearsLayoutAndDisablesSave()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42))
        {
            InputText = "КОТ — животное"
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);

        viewModel.InputText = "КОТИК — животное";

        Assert.That(viewModel.HasLayout, Is.False);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.Status, Is.EqualTo(CrosswordViewModel.WordsChangedStatus));
    }

    [Test]
    public void ParseError_KeepsPreviewAndDisablesSave()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42))
        {
            InputText = "КОТ — животное"
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
        Assert.That(viewModel.Cells, Is.Not.Empty);

        viewModel.InputText = "КОТ животное";

        Assert.That(viewModel.HasLayout, Is.True);
        Assert.That(viewModel.Cells, Is.Not.Empty);
        Assert.That(viewModel.InputMatchesLayout, Is.False);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.ExportDocxCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.IsStatusError, Is.True);
        Assert.That(viewModel.Status, Does.Contain("нет описания"));
        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void Generate_AfterParseError_KeepsPreview()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42))
        {
            InputText = "КОТ — животное"
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
        var cells = viewModel.Cells.Select(cell => cell.LetterText).ToList();

        viewModel.InputText = "КОТ животное";
        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.False);
        viewModel.GenerateCommand.Execute(null);

        Assert.That(viewModel.HasLayout, Is.True);
        Assert.That(viewModel.Cells.Select(cell => cell.LetterText).ToList(), Is.EqualTo(cells));
        Assert.That(viewModel.InputMatchesLayout, Is.False);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.IsStatusError, Is.True);
        Assert.That(viewModel.Status, Does.Contain("нет описания"));

        viewModel.InputText = "КОТ — животное";

        Assert.That(viewModel.HasLayout, Is.True);
        Assert.That(viewModel.InputMatchesLayout, Is.True);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.True);
    }

    [Test]
    public async Task Save_ExistingCrossword_UpdatesInsteadOfCreate()
    {
        var details = CrosswordFixtures.Details("Информатика", layout: CrosswordFixtures.CatAndCurrent());
        using var host = new EditorTestHost();
        host.CrosswordService.Seed(details);
        var closed = false;
        var viewModel = new CrosswordViewModel(host.Shell, details.FolderId, () => new Random(1), details)
        {
            CloseRequested = () => closed = true
        };

        Assert.That(viewModel.HasLayout, Is.True);
        Assert.That(viewModel.InputMatchesLayout, Is.True);
        Assert.That(viewModel.Status, Is.Empty);
        Assert.That(viewModel.InputText, Is.EqualTo(CrosswordInputParser.FormatLayout(details.Layout)));
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.True);

        viewModel.InputText = viewModel.InputText.Replace("животное", "домашнее животное", StringComparison.Ordinal);
        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.That(host.CrosswordService.CreateCallCount, Is.EqualTo(0));
        Assert.That(host.CrosswordService.UpdateCallCount, Is.EqualTo(1));
        Assert.That(host.CrosswordService.LastUpdatedId, Is.EqualTo(details.Id));
        Assert.That(host.CrosswordService.LastUpdatedTitle, Is.EqualTo("Информатика"));
        Assert.That(host.CrosswordService.LastUpdatedLayout!.Across[0].Clue, Is.EqualTo("домашнее животное"));
        Assert.That(viewModel.SavedId, Is.EqualTo(details.Id));
        Assert.That(closed, Is.True);
    }

    [Test]
    public async Task GenerateClues_WithExistingGrid_DoesNotRebuild()
    {
        var factoryCalls = 0;
        var viewModel = new CrosswordViewModel(() =>
        {
            factoryCalls++;
            return new Random(42);
        })
        {
            Title = "Кроссворд",
            InputText = "кот — животное\nток — электричество",
            ShowGenerateCluesDialogAsync = (words, _) =>
            {
                Assert.That(words, Has.Count.EqualTo(1));
                Assert.That(words[0], Is.EqualTo("ТОК"));
                return Task.FromResult<GeneratedCrosswordWords?>(
                    new GeneratedCrosswordWords(string.Empty, [new CrosswordEntry("ТОК", "движение зарядов")]));
            }
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
        Assert.That(factoryCalls, Is.EqualTo(1));

        viewModel.InputText = "кот — животное\nток";
        await viewModel.GenerateCluesCommand.ExecuteAsync(null);

        Assert.That(factoryCalls, Is.EqualTo(1));
        Assert.That(viewModel.HasLayout, Is.True);
        Assert.That(viewModel.InputMatchesLayout, Is.True);
        Assert.That(viewModel.InputText, Does.Contain("ТОК — движение зарядов"));
    }

    [Test]
    public void PartialGenerate_ClueEditKeepsGrid_DeletingUnplacedClearsLeftovers()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(7))
        {
            InputText = "КОТ — животное\nТОК — ток\nМИР — вселенная"
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
        Assert.That(viewModel.Unplaced, Does.Contain("МИР"));
        Assert.That(viewModel.InputMatchesLayout, Is.True);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.True);
        Assert.That(viewModel.ExportDocxCommand.CanExecute(null), Is.True);
        var cells = viewModel.Cells.Select(cell => cell.LetterText).ToList();

        viewModel.InputText = "КОТ — домашнее животное\nТОК — ток\nМИР — вселенная";

        Assert.That(viewModel.HasLayout, Is.True);
        Assert.That(viewModel.InputMatchesLayout, Is.True);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.True);
        Assert.That(viewModel.Cells.Select(cell => cell.LetterText).ToList(), Is.EqualTo(cells));
        Assert.That(viewModel.Unplaced, Does.Contain("МИР"));

        viewModel.InputText = "КОТ — домашнее животное\nТОК — ток";

        Assert.That(viewModel.HasLayout, Is.True);
        Assert.That(viewModel.InputMatchesLayout, Is.True);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.True);
        Assert.That(viewModel.Unplaced, Is.Empty);
    }

    [Test]
    public async Task PartialGenerate_SavePersistsOnlyPlacedWordsAndPatchedClues()
    {
        using var host = new EditorTestHost();
        var confirmCalls = 0;
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(7))
        {
            Title = "История",
            InputText = "КОТ — животное\nТОК — ток\nМИР — вселенная",
            ConfirmAsync = (title, message) =>
            {
                confirmCalls++;
                Assert.That(title, Is.EqualTo(CrosswordViewModel.UnplacedSaveConfirmTitle));
                Assert.That(
                    message,
                    Is.EqualTo(CrosswordViewModel.FormatUnplacedSaveConfirm(["МИР"])));
                return Task.FromResult(true);
            }
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.Unplaced, Does.Contain("МИР"));

        viewModel.InputText = "КОТ — домашнее животное\nТОК — ток\nМИР — вселенная";
        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.That(confirmCalls, Is.EqualTo(1));
        Assert.That(viewModel.SavedId, Is.Not.Null);
        var saved = host.CrosswordService.Items[viewModel.SavedId!.Value];
        Assert.That(saved.Layout.Placements.Select(placement => placement.Answer), Does.Not.Contain("МИР"));
        Assert.That(
            saved.Layout.Placements.Any(placement =>
                placement.Answer == "КОТ" && placement.Clue == "домашнее животное"),
            Is.True);
        Assert.That(saved.Layout.PlacedCount, Is.EqualTo(2));
    }

    [Test]
    public async Task PartialGenerate_SaveCancel_DoesNotPersistOrClose()
    {
        using var host = new EditorTestHost();
        var closed = false;
        var confirmCalls = 0;
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(7))
        {
            InputText = "КОТ — животное\nТОК — ток\nМИР — вселенная",
            CloseRequested = () => closed = true,
            ConfirmAsync = (_, _) =>
            {
                confirmCalls++;
                return Task.FromResult(false);
            }
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.True);

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.That(confirmCalls, Is.EqualTo(1));
        Assert.That(host.CrosswordService.CreateCallCount, Is.EqualTo(0));
        Assert.That(viewModel.SavedId, Is.Null);
        Assert.That(closed, Is.False);
        Assert.That(viewModel.HasLayout, Is.True);
    }

    [Test]
    public async Task Save_FullPlacement_DoesNotAskToDropUnplaced()
    {
        using var host = new EditorTestHost();
        var confirmCalls = 0;
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42))
        {
            InputText = "КОТ — животное",
            ConfirmAsync = (_, _) =>
            {
                confirmCalls++;
                return Task.FromResult(false);
            }
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.Unplaced, Is.Empty);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.True);

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.That(confirmCalls, Is.EqualTo(0));
        Assert.That(viewModel.SavedId, Is.Not.Null);
        Assert.That(host.CrosswordService.CreateCallCount, Is.EqualTo(1));
    }

    [Test]
    public void PartialGenerate_TypoThenFix_ClearsParseErrorStatus()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(7))
        {
            InputText = "КОТ — животное\nТОК — ток\nМИР — вселенная"
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
        Assert.That(viewModel.Unplaced, Does.Contain("МИР"));
        var generateStatus = viewModel.Status;

        viewModel.InputText = "КОТ животное\nТОК — ток\nМИР — вселенная";
        Assert.That(viewModel.IsStatusError, Is.True);
        Assert.That(viewModel.HasLayout, Is.True);

        viewModel.InputText = "КОТ — животное\nТОК — ток\nМИР — вселенная";

        Assert.That(viewModel.HasLayout, Is.True);
        Assert.That(viewModel.InputMatchesLayout, Is.True);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.True);
        Assert.That(viewModel.IsStatusError, Is.False);
        Assert.That(viewModel.Status, Is.EqualTo(generateStatus));
        Assert.That(viewModel.Status, Does.Contain("Не удалось разместить"));
    }
}
