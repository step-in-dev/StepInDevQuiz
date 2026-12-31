using Avalonia.Headless.NUnit;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class CrosswordViewModelTests
{
    [AvaloniaTest]
    public void Generate_ThenEditInput_ClearsLayoutAndDisablesExport()
    {
        var viewModel = new CrosswordViewModel(() => new Random(42))
        {
            InputText = "кот — животное\nток — электричество"
        };

        viewModel.GenerateCommand.Execute(null);

        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
        Assert.That(viewModel.ExportDocxCommand.CanExecute(null), Is.True);

        viewModel.InputText += "\nмир — планета";

        Assert.That(viewModel.HasLayout, Is.False);
        Assert.That(viewModel.Cells, Is.Empty);
        Assert.That(viewModel.Status, Is.EqualTo(CrosswordViewModel.WordsChangedStatus));
        Assert.That(viewModel.ExportDocxCommand.CanExecute(null), Is.False);
    }

    [AvaloniaTest]
    public async Task ExportDocx_AfterDirtyInput_DoesNotWriteFile()
    {
        string? writtenPath = null;
        var viewModel = new CrosswordViewModel(() => new Random(42))
        {
            InputText = "кот — животное\nток — электричество",
            PickSaveDocxPathAsync = suggested =>
            {
                writtenPath = Path.Combine(Path.GetTempPath(), suggested);
                return Task.FromResult<string?>(writtenPath);
            }
        };

        viewModel.GenerateCommand.Execute(null);
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);

        viewModel.InputText += "\nмир — планета";

        Assert.That(viewModel.ExportDocxCommand.CanExecute(null), Is.False);
        await viewModel.ExportDocxCommand.ExecuteAsync(null);

        Assert.That(writtenPath, Is.Null);
        Assert.That(viewModel.HasLayout, Is.False);
    }
}
