using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;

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
    public void Save_WithoutLayout_IsDisabled()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(1));

        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.False);
    }
}
