using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record ImportPackageMetadata(
    string? FileName = null,
    string? PackageTitle = null,
    string? PackageVersion = null,
    DateTimeOffset? ExportedAt = null,
    TimeSpan? DisplayOffset = null);

public sealed record ImportPackageItem(
    int Index,
    string Title,
    int ItemCount,
    string? FolderName,
    PackageImportMatchStatus Status = PackageImportMatchStatus.New,
    Guid? OverwriteTargetId = null,
    bool TargetHasAttempts = false);

public sealed record ImportPackageSelection(
    IReadOnlyList<PackageImportItemChoice> Choices,
    IReadOnlyList<string> FolderNames);

public partial class ImportPackageViewModel : ViewModelBase
{
    public ImportPackageViewModel(
        string windowTitle,
        string headerText,
        IReadOnlyList<string>? folders,
        IReadOnlyList<ImportPackageItem> items,
        IReadOnlySet<string>? existingFolderNames = null,
        ImportPackageMetadata? packageMetadata = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(windowTitle);
        ArgumentException.ThrowIfNullOrWhiteSpace(headerText);
        ArgumentNullException.ThrowIfNull(items);
        WindowTitle = windowTitle;
        HeaderText = headerText;
        ApplyPackageMetadata(packageMetadata);
        BuildTree(folders ?? [], items, existingFolderNames);
    }

    public string WindowTitle { get; }

    public string HeaderText { get; }

    public string? PackageSourceLabel { get; private set; }

    public string? PackageSourceToolTip { get; private set; }

    public string? PackageVersionLabel { get; private set; }

    public string? PackageDateLabel { get; private set; }

    public bool HasPackageSource => !string.IsNullOrEmpty(PackageSourceLabel);

    public bool HasPackageVersion => !string.IsNullOrEmpty(PackageVersionLabel);

    public bool HasPackageDate => !string.IsNullOrEmpty(PackageDateLabel);

    public bool HasPackageMeta => HasPackageSource || HasPackageVersion || HasPackageDate;

    public ObservableCollection<ViewModelBase> Roots { get; } = [];

    public bool HasAnyImportableItems =>
        Roots.OfType<ImportItemNodeViewModel>().Any(item => item.IsEnabled)
        || Roots.OfType<ImportFolderNodeViewModel>().Any(folder => folder.IsEnabled);

    public bool AllItemsAlreadyExist => Roots.Count > 0 && !HasAnyImportableItems;

    public bool HasDuplicateOverwriteTargets => HasDuplicateOverwriteTarget(BuildSelection().Choices);

    public Action<ImportPackageSelection?>? CloseRequested { get; set; }

    public ImportPackageSelection BuildSelection()
    {
        var choices = new List<PackageImportItemChoice>();
        var emptyFolderNames = new List<string>();

        foreach (var root in Roots)
        {
            switch (root)
            {
                case ImportItemNodeViewModel item when item is { IsEnabled: true, IsChecked: true }:
                    choices.Add(item.ToChoice());
                    break;
                case ImportFolderNodeViewModel folder when folder.Items.Count == 0:
                    if (folder is { IsEnabled: true, IsChecked: true })
                    {
                        emptyFolderNames.Add(folder.Name);
                    }

                    break;
                case ImportFolderNodeViewModel folder:
                    foreach (var nested in folder.Items.Where(node => node is { IsEnabled: true, IsChecked: true }))
                    {
                        choices.Add(nested.ToChoice());
                    }

                    break;
            }
        }

        return new ImportPackageSelection(choices, emptyFolderNames);
    }

    public static string FormatSuccessMessage(int totalCount, int overwrittenCount, int folderCount)
    {
        var addedCount = totalCount - overwrittenCount;
        if (totalCount == 0)
        {
            return $"Импортировано папок: {folderCount}";
        }

        if (overwrittenCount == 0)
        {
            return $"Импортировано: {addedCount}";
        }

        if (addedCount == 0)
        {
            return $"Заменено: {overwrittenCount}";
        }

        return $"Импортировано: {addedCount}, заменено: {overwrittenCount}";
    }

    [RelayCommand(CanExecute = nameof(CanImport))]
    private void Import()
    {
        CloseRequested?.Invoke(BuildSelection());
    }

    [RelayCommand]
    private void Cancel()
    {
        CloseRequested?.Invoke(null);
    }

    private bool CanImport()
    {
        var selection = BuildSelection();
        return (selection.Choices.Count > 0 || selection.FolderNames.Count > 0)
               && !HasDuplicateOverwriteTarget(selection.Choices);
    }

    private static bool HasDuplicateOverwriteTarget(IReadOnlyList<PackageImportItemChoice> choices)
    {
        var targets = new HashSet<Guid>();
        foreach (var choice in choices)
        {
            if (choice.Action == PackageImportAction.Overwrite
                && choice.OverwriteTargetId is Guid targetId
                && !targets.Add(targetId))
            {
                return true;
            }
        }

        return false;
    }

    internal void NotifySelectionChanged()
    {
        OnPropertyChanged(nameof(HasDuplicateOverwriteTargets));
        ImportCommand.NotifyCanExecuteChanged();
    }

    private void ApplyPackageMetadata(ImportPackageMetadata? metadata)
    {
        if (metadata is null)
        {
            return;
        }

        var title = NormalizeOptionalText(metadata.PackageTitle);
        var fileName = NormalizeOptionalText(metadata.FileName);
        PackageSourceLabel = title ?? fileName;
        PackageSourceToolTip = title is not null
                               && fileName is not null
                               && !string.Equals(title, fileName, StringComparison.OrdinalIgnoreCase)
            ? fileName
            : null;
        PackageVersionLabel = NormalizeOptionalText(metadata.PackageVersion);
        if (metadata.ExportedAt is DateTimeOffset exportedAt && exportedAt != default)
        {
            var offset = metadata.DisplayOffset ?? DateTimeOffset.Now.Offset;
            PackageDateLabel = "от " + exportedAt.ToOffset(offset).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        }
    }

    private static string? NormalizeOptionalText(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private void BuildTree(
        IReadOnlyList<string> folders,
        IReadOnlyList<ImportPackageItem> items,
        IReadOnlySet<string>? existingFolderNames)
    {
        var folderNames = folders
            .Select(name => name?.Trim() ?? string.Empty)
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, NaturalStringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var itemsByFolder = new Dictionary<string, List<ImportPackageItem>>(StringComparer.Ordinal);
        var rootItems = new List<ImportPackageItem>();

        foreach (var item in items)
        {
            var folderName = item.FolderName?.Trim() ?? string.Empty;
            if (folderName.Length == 0)
            {
                rootItems.Add(item);
                continue;
            }

            if (!itemsByFolder.TryGetValue(folderName, out var list))
            {
                list = [];
                itemsByFolder[folderName] = list;
            }

            list.Add(item);
        }

        foreach (var folderName in folderNames.Union(itemsByFolder.Keys, StringComparer.Ordinal)
                     .OrderBy(name => name, NaturalStringComparer.CurrentCultureIgnoreCase))
        {
            var hasItems = itemsByFolder.TryGetValue(folderName, out var nested) && nested.Count > 0;
            var isExistingEmpty = !hasItems && existingFolderNames?.Contains(folderName) == true;
            var folder = new ImportFolderNodeViewModel(folderName, this, isExistingEmpty);
            if (hasItems)
            {
                foreach (var item in nested!
                             .OrderBy(entry => entry.Title, NaturalStringComparer.CurrentCultureIgnoreCase)
                             .ThenBy(entry => entry.Index))
                {
                    folder.Items.Add(new ImportItemNodeViewModel(item, this, folder));
                }
            }

            folder.SyncFromChildren();
            Roots.Add(folder);
        }

        foreach (var item in rootItems
                     .OrderBy(entry => entry.Title, NaturalStringComparer.CurrentCultureIgnoreCase)
                     .ThenBy(entry => entry.Index))
        {
            Roots.Add(new ImportItemNodeViewModel(item, this, parent: null));
        }
    }
}
