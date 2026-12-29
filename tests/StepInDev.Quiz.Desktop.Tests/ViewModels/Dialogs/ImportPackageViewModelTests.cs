using StepInDev.Quiz.Application;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels.Dialogs;

[TestFixture]
public sealed class ImportPackageViewModelTests
{
    private static readonly string[] ExpectedNaturalFolders = ["Информатика 6 класс", "Информатика 10 класс"];
    private static readonly string[] ExpectedNaturalItems = ["1. Введение", "2. Основы", "10. Итоговый"];

    [Test]
    public void InitialState_AppliesNewIdenticalAndChangedDefaults()
    {
        var targetId = Guid.NewGuid();
        var vm = new ImportPackageViewModel(
            "Импорт тестов",
            "Выберите",
            ["Папка"],
            [
                new ImportPackageItem(0, "Новый", 3, "Папка", PackageImportMatchStatus.New),
                new ImportPackageItem(1, "Совпадает", 4, "Папка", PackageImportMatchStatus.Identical),
                new ImportPackageItem(2, "Изменён", 5, "Папка", PackageImportMatchStatus.Changed, targetId, TargetHasAttempts: true)
            ]);

        var folder = vm.Roots.OfType<ImportFolderNodeViewModel>().Single();
        var newItem = folder.Items.Single(item => item.Index == 0);
        var identicalItem = folder.Items.Single(item => item.Index == 1);
        var changedItem = folder.Items.Single(item => item.Index == 2);

        Assert.Multiple(() =>
        {
            Assert.That(newItem.IsEnabled, Is.True);
            Assert.That(newItem.IsChecked, Is.True);

            Assert.That(identicalItem.IsEnabled, Is.False);
            Assert.That(identicalItem.IsChecked, Is.False);

            Assert.That(changedItem.IsEnabled, Is.True);
            Assert.That(changedItem.IsChecked, Is.False);
            Assert.That(changedItem.SelectedActionOption?.Action, Is.EqualTo(PackageImportAction.AddCopy));
            Assert.That(changedItem.ShowAttemptsHint, Is.False);

            Assert.That(folder.IsEnabled, Is.True);
            Assert.That(folder.IsChecked, Is.Null);
        });
    }

    [Test]
    public void FolderToggle_OnlyAffectsEnabledChildren()
    {
        var targetId = Guid.NewGuid();
        var vm = new ImportPackageViewModel(
            "Импорт тестов",
            "Выберите",
            ["Папка"],
            [
                new ImportPackageItem(0, "Новый", 3, "Папка", PackageImportMatchStatus.New),
                new ImportPackageItem(1, "Совпадает", 4, "Папка", PackageImportMatchStatus.Identical),
                new ImportPackageItem(2, "Изменён", 5, "Папка", PackageImportMatchStatus.Changed, targetId)
            ]);

        var folder = vm.Roots.OfType<ImportFolderNodeViewModel>().Single();
        folder.IsChecked = true;

        Assert.Multiple(() =>
        {
            Assert.That(folder.Items.Single(item => item.Index == 0).IsChecked, Is.True);
            Assert.That(folder.Items.Single(item => item.Index == 1).IsChecked, Is.False);
            Assert.That(folder.Items.Single(item => item.Index == 2).IsChecked, Is.True);
        });

        folder.IsChecked = false;
        Assert.That(folder.Items.All(item => !item.IsChecked), Is.True);
        Assert.That(vm.ImportCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void ChangedItem_OverwriteAndAttemptsHintAndMultiMatchCopyOnly()
    {
        var targetId = Guid.NewGuid();
        var vm = new ImportPackageViewModel(
            "Импорт тестов",
            "Выберите",
            [],
            [
                new ImportPackageItem(0, "С попытками", 5, null, PackageImportMatchStatus.Changed, targetId, TargetHasAttempts: true),
                new ImportPackageItem(1, "Дубликат", 2, null, PackageImportMatchStatus.Changed, OverwriteTargetId: null)
            ]);

        var singleMatch = vm.Roots.OfType<ImportItemNodeViewModel>().Single(item => item.Index == 0);
        var multiMatch = vm.Roots.OfType<ImportItemNodeViewModel>().Single(item => item.Index == 1);

        singleMatch.IsChecked = true;
        Assert.That(singleMatch.ShowAttemptsHint, Is.False);
        singleMatch.SelectedActionOption = ImportConflictActionOption.Overwrite;
        Assert.That(singleMatch.ShowAttemptsHint, Is.True);

        multiMatch.IsChecked = true;
        Assert.Multiple(() =>
        {
            Assert.That(multiMatch.CanOverwrite, Is.False);
            Assert.That(multiMatch.ShowCopyOnlyNote, Is.True);
        });

        var selection = vm.BuildSelection();
        Assert.That(selection.Choices, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            var overwriteChoice = selection.Choices.Single(c => c.Index == 0);
            Assert.That(overwriteChoice.Action, Is.EqualTo(PackageImportAction.Overwrite));
            Assert.That(overwriteChoice.OverwriteTargetId, Is.EqualTo(targetId));

            var copyChoice = selection.Choices.Single(c => c.Index == 1);
            Assert.That(copyChoice.Action, Is.EqualTo(PackageImportAction.AddCopy));
            Assert.That(copyChoice.OverwriteTargetId, Is.Null);
        });
    }

    [Test]
    public void AllExisting_ShowsBannerAndDisablesImport()
    {
        var vm = new ImportPackageViewModel(
            "Импорт тестов",
            "Выберите",
            ["Готовая", "Пустая"],
            [
                new ImportPackageItem(0, "Уже есть", 3, "Готовая", PackageImportMatchStatus.Identical)
            ],
            new HashSet<string>(StringComparer.Ordinal) { "Готовая", "Пустая" });

        Assert.Multiple(() =>
        {
            Assert.That(vm.AllItemsAlreadyExist, Is.True);
            Assert.That(vm.Roots.OfType<ImportFolderNodeViewModel>().All(folder => !folder.IsEnabled), Is.True);
            Assert.That(vm.ImportCommand.CanExecute(null), Is.False);
        });
    }

    [Test]
    public void SelectedActionOption_NullDoesNotThrowAndFallsBackToAddCopy()
    {
        var targetId = Guid.NewGuid();
        var vm = new ImportPackageViewModel(
            "Импорт тестов",
            "Выберите",
            [],
            [
                new ImportPackageItem(0, "С попытками", 5, null, PackageImportMatchStatus.Changed, targetId, TargetHasAttempts: true)
            ]);

        var item = vm.Roots.OfType<ImportItemNodeViewModel>().Single();
        item.IsChecked = true;
        item.SelectedActionOption = null;

        Assert.Multiple(() =>
        {
            Assert.That(item.ShowAttemptsHint, Is.False);
            Assert.That(item.ToChoice(), Is.EqualTo(new PackageImportItemChoice(0, PackageImportAction.AddCopy)));
        });
    }

    [Test]
    public void DuplicateOverwriteTargets_DisablesImportUntilResolved()
    {
        var sharedTargetId = Guid.NewGuid();
        var vm = new ImportPackageViewModel(
            "Импорт тестов",
            "Выберите",
            [],
            [
                new ImportPackageItem(0, "Вариант 1", 3, null, PackageImportMatchStatus.Changed, sharedTargetId),
                new ImportPackageItem(1, "Вариант 2", 4, null, PackageImportMatchStatus.Changed, sharedTargetId)
            ]);

        var first = vm.Roots.OfType<ImportItemNodeViewModel>().Single(item => item.Index == 0);
        var second = vm.Roots.OfType<ImportItemNodeViewModel>().Single(item => item.Index == 1);

        first.IsChecked = true;
        first.SelectedActionOption = ImportConflictActionOption.Overwrite;
        second.IsChecked = true;
        second.SelectedActionOption = ImportConflictActionOption.Overwrite;

        Assert.Multiple(() =>
        {
            Assert.That(vm.HasDuplicateOverwriteTargets, Is.True);
            Assert.That(vm.ImportCommand.CanExecute(null), Is.False);
        });

        second.SelectedActionOption = ImportConflictActionOption.AddCopy;

        Assert.Multiple(() =>
        {
            Assert.That(vm.HasDuplicateOverwriteTargets, Is.False);
            Assert.That(vm.ImportCommand.CanExecute(null), Is.True);
        });
    }

    [Test]
    public void FormatSuccessMessage_HandlesAllCombinations()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ImportPackageViewModel.FormatSuccessMessage(0, 0, 2), Is.EqualTo("Импортировано папок: 2"));
            Assert.That(ImportPackageViewModel.FormatSuccessMessage(3, 0, 1), Is.EqualTo("Импортировано: 3"));
            Assert.That(ImportPackageViewModel.FormatSuccessMessage(2, 2, 0), Is.EqualTo("Заменено: 2"));
            Assert.That(ImportPackageViewModel.FormatSuccessMessage(3, 1, 1), Is.EqualTo("Импортировано: 2, заменено: 1"));
        });
    }

    [Test]
    public void BuildTree_UsesNaturalSortForFoldersAndNumberedItems()
    {
        var vm = new ImportPackageViewModel(
            "Импорт кроссвордов",
            "Выберите",
            ["Информатика 10 класс", "Информатика 6 класс"],
            [
                new ImportPackageItem(0, "10. Итоговый", 12, "Информатика 6 класс"),
                new ImportPackageItem(1, "2. Основы", 10, "Информатика 6 класс"),
                new ImportPackageItem(2, "1. Введение", 8, "Информатика 6 класс"),
                new ImportPackageItem(3, "10. Итоговый", 12, null),
                new ImportPackageItem(4, "2. Основы", 10, null),
                new ImportPackageItem(5, "1. Введение", 8, null)
            ]);

        var folders = vm.Roots.OfType<ImportFolderNodeViewModel>().ToList();
        var grade6Items = folders[0].Items.Select(item => item.Title).ToList();
        var rootItems = vm.Roots.OfType<ImportItemNodeViewModel>().Select(item => item.Title).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(folders.Select(f => f.Name), Is.EqualTo(ExpectedNaturalFolders));
            Assert.That(grade6Items, Is.EqualTo(ExpectedNaturalItems));
            Assert.That(rootItems, Is.EqualTo(ExpectedNaturalItems));
        });
    }

    [Test]
    public void PackageMetadata_FormatsOfficialUserAndEmptyStates()
    {
        var exportedAt = new DateTimeOffset(2026, 12, 29, 16, 49, 0, TimeSpan.Zero);

        var official = new ImportPackageViewModel(
            "Импорт кроссвордов",
            "Выберите",
            [],
            [],
            packageMetadata: new ImportPackageMetadata(
                FileName: "informatics-rb-crosswords-ru-v1.2.0.sidcross",
                PackageTitle: "Информатика 6–8 классы — все кроссворды",
                PackageVersion: "v1.2.0",
                ExportedAt: exportedAt,
                DisplayOffset: TimeSpan.Zero));

        var userExport = new ImportPackageViewModel(
            "Импорт тестов",
            "Выберите",
            [],
            [],
            packageMetadata: new ImportPackageMetadata(
                FileName: "my-tests.sidquiz",
                ExportedAt: exportedAt,
                DisplayOffset: TimeSpan.Zero));

        var empty = new ImportPackageViewModel("Импорт тестов", "Выберите", [], []);

        Assert.Multiple(() =>
        {
            Assert.That(official.HasPackageMeta, Is.True);
            Assert.That(official.PackageSourceLabel, Is.EqualTo("Информатика 6–8 классы — все кроссворды"));
            Assert.That(official.PackageSourceToolTip, Is.EqualTo("informatics-rb-crosswords-ru-v1.2.0.sidcross"));
            Assert.That(official.ShowTrimmedSourceToolTip, Is.False);
            Assert.That(official.PackageVersionLabel, Is.EqualTo("v1.2.0"));
            Assert.That(official.PackageDateLabel, Is.EqualTo("от 29.12.2026"));

            Assert.That(userExport.HasPackageMeta, Is.True);
            Assert.That(userExport.PackageSourceLabel, Is.EqualTo("my-tests.sidquiz"));
            Assert.That(userExport.PackageSourceToolTip, Is.Null);
            Assert.That(userExport.ShowTrimmedSourceToolTip, Is.True);
            Assert.That(userExport.HasPackageVersion, Is.False);
            Assert.That(userExport.HasPackageDate, Is.True);
            Assert.That(userExport.PackageDateLabel, Is.EqualTo("от 29.12.2026"));

            Assert.That(empty.HasPackageMeta, Is.False);
        });
    }
}
