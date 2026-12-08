using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class LibrarySelectionTests
{
    private static readonly DateTimeOffset Day = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public void BuildDeleteConfirmMessage_IgnoresDateGroupInMixedSelection()
    {
        var item = new QuizNodeViewModel(new QuizLibraryEntry(Guid.NewGuid(), "Дроби", Day, FolderId: null));
        var group = new LibraryDateGroupNodeViewModel(LibraryDateBucket.Today);
        ViewModelBase[] selected = [group, item];

        var message = LibrarySelection.BuildDeleteConfirmMessage(selected, "тест", "тесты");

        Assert.That(message, Is.EqualTo("Удалить тест «Дроби»?"));
    }

    [Test]
    public void SuggestExportFileName_IgnoresDateGroupInMixedSelection()
    {
        var item = new QuizNodeViewModel(new QuizLibraryEntry(Guid.NewGuid(), "Дроби", Day, FolderId: null));
        var group = new LibraryDateGroupNodeViewModel(LibraryDateBucket.Today);
        ViewModelBase[] selected = [group, item];

        var name = LibrarySelection.SuggestExportFileName(selected, "quiz", ".sidquiz", "quizzes.sidquiz");

        Assert.That(name, Is.EqualTo("Дроби.sidquiz"));
    }
}
