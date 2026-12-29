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

    [AvaloniaTest]
    public void ImportPackageDialog_NumberedPackWithVersionMetadata()
    {
        var vm = new ImportPackageViewModel(
            "Импорт кроссвордов",
            "Выберите кроссворды и папки для импорта",
            ["Информатика 6 класс"],
            [
                new ImportPackageItem(0, "1. Информация и информатика", 12, "Информатика 6 класс"),
                new ImportPackageItem(1, "2. Основы работы с компьютером", 14, "Информатика 6 класс"),
                new ImportPackageItem(2, "3. Обработка растровых изображений", 12, "Информатика 6 класс"),
                new ImportPackageItem(3, "4. Создание текстовых документов", 14, "Информатика 6 класс"),
                new ImportPackageItem(4, "5. Компьютерные презентации", 12, "Информатика 6 класс"),
                new ImportPackageItem(5, "6. Алгоритмы и исполнители", 12, "Информатика 6 класс"),
                new ImportPackageItem(6, "7. Интернет и электронная почта", 14, "Информатика 6 класс"),
                new ImportPackageItem(7, "8. Итоговый за 6 класс", 18, "Информатика 6 класс")
            ],
            packageMetadata: new ImportPackageMetadata(
                FileName: "informatics-rb-crosswords-ru-v1.2.0.sidcross",
                PackageTitle: "Информатика 6–8 классы — все кроссворды",
                PackageVersion: "v1.2.0",
                ExportedAt: new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero),
                DisplayOffset: TimeSpan.Zero));

        var window = new ImportPackageWindow { DataContext = vm };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "import-package-dialog-versioned-pack"));
        window.Close();
    }

    [AvaloniaTest]
    public void ImportPackageDialog_UserExportWithoutVersion()
    {
        var vm = new ImportPackageViewModel(
            "Импорт тестов",
            "Выберите тесты и папки для импорта",
            ["7 класс"],
            [
                new ImportPackageItem(0, "1. Переменные и типы", 8, "7 класс"),
                new ImportPackageItem(1, "2. Условия и циклы", 10, "7 класс")
            ],
            packageMetadata: new ImportPackageMetadata(
                FileName: "my-tests.sidquiz",
                ExportedAt: new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero),
                DisplayOffset: TimeSpan.Zero));

        var window = new ImportPackageWindow { DataContext = vm };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "import-package-dialog-user-export"));
        window.Close();
    }
}
