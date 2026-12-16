using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class MaterialPickerViewModelTests
{
    [Test]
    public void DefaultSelections_SelectStepInDevChipAndOption()
    {
        var picker = new MaterialPickerViewModel();

        Assert.That(picker.SelectedMaterials, Is.EqualTo(new[] { MaterialSelection.BuiltIn("stepindev") }));
        Assert.That(picker.HasSelectedMaterials, Is.True);
        Assert.That(picker.AddButtonText, Is.EqualTo("+"));
        Assert.That(picker.SelectedChips, Has.Count.EqualTo(1));
        Assert.That(picker.SelectedChips[0].Label, Is.EqualTo("StepInDev"));
        Assert.That(picker.SelectedChips[0].IsBuiltIn, Is.True);
        Assert.That(picker.SelectedChips[0].IsMissing, Is.False);
        Assert.That(picker.SelectedChips[0].ToolTip, Does.Contain("6 файлов"));
        Assert.That(picker.BuiltInOptions.Single(option => option.PackId == "stepindev").IsSelected, Is.True);
        Assert.That(picker.BuiltInOptions.Single(option => option.PackId == "programs-rb").IsSelected, Is.False);
    }

    [Test]
    public void TogglingBuiltInOption_AddsAndRemovesChipImmediately()
    {
        var picker = new MaterialPickerViewModel([]);
        var programs = picker.BuiltInOptions.Single(option => option.PackId == "programs-rb");

        programs.IsSelected = true;

        Assert.That(picker.SelectedMaterials, Is.EqualTo(new[] { MaterialSelection.BuiltIn("programs-rb") }));
        Assert.That(picker.SelectedChips[0].Label, Is.EqualTo("Программы по инф-ке РБ 2026/2027"));

        programs.IsSelected = false;

        Assert.That(picker.SelectedMaterials, Is.Empty);
        Assert.That(picker.HasSelectedMaterials, Is.False);
        Assert.That(picker.AddButtonText, Is.EqualTo("+ Материалы"));
    }

    [Test]
    public async Task AddFolderAndFilesCommands_AppendChipsAndDeduplicate()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        var filePath = Path.Combine(folder.FullName, "notes.txt");
        await File.WriteAllTextAsync(filePath, "notes");
        try
        {
            var picker = new MaterialPickerViewModel([]);
            picker.PickFolderAsync = () => Task.FromResult<string?>(folder.FullName);
            picker.PickFilesAsync = () => Task.FromResult<IReadOnlyList<string>>([filePath]);

            await picker.AddFolderCommand.ExecuteAsync(null);
            await picker.AddFolderCommand.ExecuteAsync(null);
            await picker.AddFilesCommand.ExecuteAsync(null);

            Assert.That(picker.SelectedMaterials, Is.EqualTo(new[]
            {
                MaterialSelection.Folder(folder.FullName),
                MaterialSelection.File(filePath)
            }));
            Assert.That(picker.SelectedChips[0].IsFolder, Is.True);
            Assert.That(picker.SelectedChips[1].IsFile, Is.True);
            Assert.That(picker.SelectedChips[1].Label, Is.EqualTo("notes.txt"));
        }
        finally
        {
            Directory.Delete(folder.FullName, recursive: true);
        }
    }

    [Test]
    public void RemoveChip_RemovesSelectionAndUnchecksBuiltInOption()
    {
        var picker = new MaterialPickerViewModel();

        picker.RemoveChipCommand.Execute(picker.SelectedChips[0]);

        Assert.That(picker.SelectedMaterials, Is.Empty);
        Assert.That(picker.BuiltInOptions.Single(option => option.PackId == "stepindev").IsSelected, Is.False);
    }

    [Test]
    public void MissingCustomPath_ChipShowsWarningState()
    {
        var picker = new MaterialPickerViewModel([]);
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "gone.txt");

        picker.SetSelections([MaterialSelection.File(missing), MaterialSelection.Folder(missing + "-dir")]);

        Assert.That(picker.SelectedChips, Has.Count.EqualTo(2));
        Assert.That(picker.SelectedChips[0].IsMissing, Is.True);
        Assert.That(picker.SelectedChips[0].ToolTip, Does.Contain("Не найдено"));
        Assert.That(picker.SelectedChips[1].IsMissing, Is.True);
    }

    [Test]
    public async Task AddDroppedPaths_AddsFolderAndTxt_ReportsPdf()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        var txtPath = Path.Combine(folder.FullName, "lesson.md");
        var pdfPath = Path.Combine(folder.FullName, "book.pdf");
        await File.WriteAllTextAsync(txtPath, "text");
        await File.WriteAllTextAsync(pdfPath, "%PDF");
        try
        {
            var picker = new MaterialPickerViewModel([]);
            string? reported = null;
            picker.ReportStatus = (message, _) => reported = message;

            picker.AddDroppedPaths([folder.FullName, txtPath, pdfPath]);

            Assert.That(picker.SelectedMaterials, Is.EqualTo(new[]
            {
                MaterialSelection.Folder(folder.FullName),
                MaterialSelection.File(txtPath)
            }));
            Assert.That(reported, Does.Contain("book.pdf"));
        }
        finally
        {
            Directory.Delete(folder.FullName, recursive: true);
        }
    }

    [Test]
    public async Task AddDroppedPaths_ValidDropAfterUnsupported_ClearsWarning()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        var txtPath = Path.Combine(folder.FullName, "lesson.txt");
        var pdfPath = Path.Combine(folder.FullName, "book.pdf");
        await File.WriteAllTextAsync(txtPath, "text");
        await File.WriteAllTextAsync(pdfPath, "%PDF");
        try
        {
            var picker = new MaterialPickerViewModel([]);
            var reported = new List<string>();
            picker.ReportStatus = (message, _) => reported.Add(message);

            picker.AddDroppedPaths([pdfPath]);
            picker.AddDroppedPaths([txtPath]);

            Assert.That(reported, Has.Count.EqualTo(2));
            Assert.That(reported[0], Does.Contain("book.pdf"));
            Assert.That(reported[1], Is.Empty);
        }
        finally
        {
            Directory.Delete(folder.FullName, recursive: true);
        }
    }

    [Test]
    public async Task AddFilesCommand_PickerThrows_ReportsErrorInsteadOfThrowing()
    {
        var picker = new MaterialPickerViewModel([]);
        string? reported = null;
        var reportedError = false;
        picker.ReportStatus = (message, isError) =>
        {
            reported = message;
            reportedError = isError;
        };
        picker.PickFilesAsync = () => throw new InvalidOperationException("boom");

        await picker.AddFilesCommand.ExecuteAsync(null);

        Assert.That(reported, Does.Contain("Ошибка выбора файлов: boom"));
        Assert.That(reportedError, Is.True);
        Assert.That(picker.SelectedMaterials, Is.Empty);
    }

    [Test]
    public async Task AddFolderCommand_BusyWhilePickerOpen_DoesNotAddSelection()
    {
        var picker = new MaterialPickerViewModel([]);
        picker.PickFolderAsync = () =>
        {
            picker.IsBusy = true;
            return Task.FromResult<string?>("/lessons");
        };

        await picker.AddFolderCommand.ExecuteAsync(null);

        Assert.That(picker.SelectedMaterials, Is.Empty);
    }

    [Test]
    public async Task AddFolderCommand_AfterUnsupportedDrop_ClearsWarning()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        try
        {
            var picker = new MaterialPickerViewModel([]);
            var reported = new List<string>();
            picker.ReportStatus = (message, _) => reported.Add(message);
            picker.PickFolderAsync = () => Task.FromResult<string?>(folder.FullName);

            picker.AddDroppedPaths([Path.Combine(folder.FullName, "book.pdf")]);
            await picker.AddFolderCommand.ExecuteAsync(null);

            Assert.That(reported, Has.Count.EqualTo(2));
            Assert.That(reported[^1], Is.Empty);
            Assert.That(picker.SelectedMaterials, Does.Contain(MaterialSelection.Folder(folder.FullName)));
        }
        finally
        {
            Directory.Delete(folder.FullName, recursive: true);
        }
    }

    [Test]
    public void Busy_TogglingBuiltInOption_RevertsWithoutChangingSelections()
    {
        var picker = new MaterialPickerViewModel([]);
        var programs = picker.BuiltInOptions.Single(option => option.PackId == "programs-rb");
        picker.IsBusy = true;

        programs.IsSelected = true;

        Assert.That(programs.IsSelected, Is.False);
        Assert.That(picker.SelectedMaterials, Is.Empty);
    }

    [Test]
    public void RemoveChip_ClearsReportedStatus()
    {
        var picker = new MaterialPickerViewModel();
        var reported = new List<string>();
        picker.ReportStatus = (message, _) => reported.Add(message);

        picker.RemoveChipCommand.Execute(picker.SelectedChips[0]);

        Assert.That(reported, Has.Count.EqualTo(1));
        Assert.That(reported[0], Is.Empty);
    }

    [Test]
    public void SetSelections_ExplicitEmpty_StaysEmpty()
    {
        var picker = new MaterialPickerViewModel();
        picker.SetSelections([]);

        Assert.That(picker.SelectedMaterials, Is.Empty);
        Assert.That(picker.BuiltInOptions.All(option => !option.IsSelected), Is.True);
    }

    [Test]
    public void BuiltInChipToolTip_UsesRussianPluralForm()
    {
        var picker = new MaterialPickerViewModel([MaterialSelection.BuiltIn("programs-rb")]);

        Assert.That(picker.SelectedChips[0].ToolTip, Does.Contain("3 файла"));
        Assert.That(picker.SelectedChips[0].ToolTip, Does.Not.Contain("3 файлов"));
    }

    [Test]
    public void Busy_DisablesChipRemoveCommand()
    {
        var picker = new MaterialPickerViewModel();
        var chip = picker.SelectedChips[0];

        picker.IsBusy = true;

        Assert.That(chip.RemoveCommand.CanExecute(null), Is.False);

        picker.IsBusy = false;

        Assert.That(chip.RemoveCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void SetSelections_TrailingSlashFolder_Deduplicates()
    {
        var picker = new MaterialPickerViewModel([]);

        picker.SetSelections(
        [
            MaterialSelection.Folder("/lessons"),
            MaterialSelection.Folder("/lessons/")
        ]);

        Assert.That(picker.SelectedMaterials, Has.Count.EqualTo(1));
    }

    [Test]
    public void SetSelections_NormalizesDuplicatesAndBlanks()
    {
        var picker = new MaterialPickerViewModel([]);

        picker.SetSelections(
        [
            MaterialSelection.Folder("  /lessons  "),
            MaterialSelection.Folder("/lessons"),
            MaterialSelection.File(" ")
        ]);

        Assert.That(picker.SelectedMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/lessons") }));
    }
}
