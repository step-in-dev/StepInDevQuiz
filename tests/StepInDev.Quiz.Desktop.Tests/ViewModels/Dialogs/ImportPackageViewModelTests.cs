using StepInDev.Quiz.Application;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels.Dialogs;

[TestFixture]
public sealed class ImportPackageViewModelTests
{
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
}
