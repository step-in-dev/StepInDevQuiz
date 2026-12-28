using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using StepInDev.Quiz.Application;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;

[TestFixture]
public sealed class ImportPackageDialogScreenshots
{
    [AvaloniaTest]
    public void ImportPackageDialog_ConflictsAndOptions()
    {
        var vm = new ImportPackageViewModel(
            "Импорт тестов",
            "Выберите тесты и папки для импорта",
            ["7 класс", "Архив"],
            [
                new ImportPackageItem(0, "Переменные и типы", 8, "7 класс", PackageImportMatchStatus.New),
                new ImportPackageItem(1, "Введение в Python", 6, "7 класс", PackageImportMatchStatus.Identical),
                new ImportPackageItem(
                    2,
                    "Цикл for",
                    10,
                    "7 класс",
                    PackageImportMatchStatus.Changed,
                    Guid.NewGuid(),
                    TargetHasAttempts: true),
                new ImportPackageItem(
                    3,
                    "Условный оператор и вложенные ветвления в Python (расширенный вариант для профильной группы)",
                    7,
                    "7 класс",
                    PackageImportMatchStatus.Changed,
                    Guid.NewGuid(),
                    TargetHasAttempts: false),
                new ImportPackageItem(
                    4,
                    "Срезы строк",
                    5,
                    "7 класс",
                    PackageImportMatchStatus.Changed,
                    OverwriteTargetId: null),
                new ImportPackageItem(
                    5,
                    "Функции и области видимости",
                    6,
                    "7 класс",
                    PackageImportMatchStatus.Changed,
                    Guid.NewGuid(),
                    TargetHasAttempts: false),
                new ImportPackageItem(6, "Повторение 6 класс", 9, "Архив", PackageImportMatchStatus.Identical)
            ],
            new HashSet<string>(StringComparer.Ordinal) { "7 класс", "Архив" });

        var folder = vm.Roots.OfType<ImportFolderNodeViewModel>().Single(node => node.Name == "7 класс");
        var withAttempts = folder.Items.Single(item => item.Index == 2);
        withAttempts.IsChecked = true;
        withAttempts.SelectedActionOption = ImportConflictActionOption.Overwrite;

        var longTitleChanged = folder.Items.Single(item => item.Index == 3);
        longTitleChanged.IsChecked = true;

        var window = new ImportPackageWindow { DataContext = vm };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "import-package-dialog-conflicts"));
        window.Close();
    }

    [AvaloniaTest]
    public void ImportPackageDialog_AllItemsAlreadyExist()
    {
        var vm = new ImportPackageViewModel(
            "Импорт тестов",
            "Выберите тесты и папки для импорта",
            ["7 класс"],
            [
                new ImportPackageItem(0, "Введение в Python", 6, "7 класс", PackageImportMatchStatus.Identical),
                new ImportPackageItem(1, "Цикл while", 8, "7 класс", PackageImportMatchStatus.Identical)
            ],
            new HashSet<string>(StringComparer.Ordinal) { "7 класс" });

        var window = new ImportPackageWindow { DataContext = vm };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(vm.AllItemsAlreadyExist, Is.True);
        Assert.That(vm.ImportCommand.CanExecute(null), Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "import-package-dialog-all-existing"));
        window.Close();
    }
}
