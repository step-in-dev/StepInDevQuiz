using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>One built-in pack row in the materials flyout; checking it toggles the pack.</summary>
public sealed partial class BuiltInMaterialOptionViewModel : ViewModelBase
{
    public BuiltInMaterialOptionViewModel(BuiltInMaterialPack pack, int fileCount)
    {
        PackId = pack.Id;
        DisplayName = pack.DisplayName;
        Description = pack.Description;
        FileCount = fileCount;
    }

    public string PackId { get; }

    public string DisplayName { get; }

    public string Description { get; }

    public int FileCount { get; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}

/// <summary>One selected material shown as a chip in the composer footer.</summary>
public sealed partial class MaterialChipViewModel : ViewModelBase
{
    private readonly Action _remove;
    private readonly Func<bool> _canRemove;

    public MaterialChipViewModel(MaterialSelection selection, Action remove, Func<bool>? canRemove = null)
    {
        Selection = selection;
        _remove = remove;
        _canRemove = canRemove ?? (() => true);
        IsMissing = CheckMissing(selection);
        Label = CreateLabel(selection);
        ToolTip = CreateToolTip(selection, IsMissing);
    }

    public MaterialSelection Selection { get; }

    public string Label { get; }

    public string ToolTip { get; }

    public bool IsMissing { get; }

    public bool IsBuiltIn => Selection.Kind == MaterialSelectionKind.BuiltInPack;

    public bool IsFolder => Selection.Kind == MaterialSelectionKind.Folder;

    public bool IsFile => Selection.Kind == MaterialSelectionKind.File;

    [RelayCommand(CanExecute = nameof(CanRemove))]
    private void Remove() => _remove();

    internal void NotifyRemoveCanExecuteChanged() => RemoveCommand.NotifyCanExecuteChanged();

    private bool CanRemove() => _canRemove();

    private static string CreateLabel(MaterialSelection selection)
    {
        if (selection.Kind == MaterialSelectionKind.BuiltInPack)
        {
            return BuiltInMaterialCatalog.TryGetPack(selection.Value, out var pack)
                ? pack.DisplayName
                : selection.Value;
        }

        var name = Path.GetFileName(selection.Value.Trim().TrimEnd('/', '\\'));
        return string.IsNullOrWhiteSpace(name) ? selection.Value : name;
    }

    private static string CreateToolTip(MaterialSelection selection, bool isMissing)
    {
        if (selection.Kind == MaterialSelectionKind.BuiltInPack)
        {
            if (!BuiltInMaterialCatalog.TryGetPack(selection.Value, out var pack))
            {
                return $"Встроенный материал не найден: {selection.Value}";
            }

            var count = BuiltInMaterialCatalog.CountFiles(pack);
            return $"{pack.DisplayName} — {count} {FilesWord(count)}";
        }

        return isMissing
            ? $"Не найдено: {selection.Value}"
            : selection.Value;
    }

    private static string FilesWord(int count)
    {
        var lastDigit = count % 10;
        var lastTwoDigits = count % 100;
        if (lastDigit == 1 && lastTwoDigits != 11)
        {
            return "файл";
        }

        if (lastDigit is >= 2 and <= 4 && lastTwoDigits is < 12 or > 14)
        {
            return "файла";
        }

        return "файлов";
    }

    private static bool CheckMissing(MaterialSelection selection)
    {
        return selection.Kind switch
        {
            MaterialSelectionKind.BuiltInPack =>
                !BuiltInMaterialCatalog.TryGetPack(selection.Value, out _),
            MaterialSelectionKind.Folder => !Directory.Exists(selection.Value),
            MaterialSelectionKind.File => !File.Exists(selection.Value),
            _ => true
        };
    }
}

/// <summary>
/// Material selection state for a generation dialog: built-in pack toggles,
/// custom folder/file chips, and dropped-path handling. Chips are edited in
/// place; the owning dialog persists them only when generation starts.
/// </summary>
public partial class MaterialPickerViewModel : ViewModelBase
{
    private readonly List<MaterialSelection> _selections;

    public MaterialPickerViewModel(IReadOnlyList<MaterialSelection>? initialSelections = null)
    {
        _selections = [.. MaterialSelection.NormalizeList(initialSelections ?? BuiltInMaterialCatalog.DefaultSelections)];
        BuiltInOptions = BuiltInMaterialCatalog.Packs
            .Select(pack => new BuiltInMaterialOptionViewModel(pack, BuiltInMaterialCatalog.CountFiles(pack)))
            .ToList();
        foreach (var option in BuiltInOptions)
        {
            option.PropertyChanged += OnBuiltInOptionChanged;
            option.IsSelected = ContainsBuiltIn(option.PackId);
        }

        RebuildChips();
    }

    public Func<Task<IReadOnlyList<string>>>? PickFilesAsync { get; set; }

    public Func<Task<string?>>? PickFolderAsync { get; set; }

    /// <summary>Non-blocking status callback (e.g. unsupported dropped files).</summary>
    public Action<string, bool>? ReportStatus { get; set; }

    public IReadOnlyList<BuiltInMaterialOptionViewModel> BuiltInOptions { get; }

    public ObservableCollection<MaterialChipViewModel> SelectedChips { get; } = [];

    public IReadOnlyList<MaterialSelection> SelectedMaterials =>
        MaterialSelection.NormalizeList(_selections);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddFilesCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveChipCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AddButtonText))]
    public partial bool HasSelectedMaterials { get; private set; }

    public string AddButtonText => HasSelectedMaterials ? "+" : "+ Материалы";

    public void SetSelections(IReadOnlyList<MaterialSelection>? selections)
    {
        _selections.Clear();
        _selections.AddRange(MaterialSelection.NormalizeList(
            selections ?? BuiltInMaterialCatalog.DefaultSelections));
        SyncBuiltInOptions();
        RebuildChips();
    }

    [RelayCommand(CanExecute = nameof(CanEditMaterials))]
    private async Task AddFilesAsync()
    {
        if (PickFilesAsync is null)
        {
            return;
        }

        IReadOnlyList<string> paths;
        try
        {
            paths = await PickFilesAsync();
        }
        catch (Exception ex)
        {
            ReportStatus?.Invoke($"Ошибка выбора файлов: {ex.Message}", true);
            return;
        }

        // The picker may be non-modal on some platforms: generation may have
        // started while it was open, so re-check before mutating selections.
        if (IsBusy)
        {
            return;
        }

        AddPaths(paths, reportUnsupported: true);
    }

    [RelayCommand(CanExecute = nameof(CanEditMaterials))]
    private async Task AddFolderAsync()
    {
        if (PickFolderAsync is null)
        {
            return;
        }

        string? path;
        try
        {
            path = await PickFolderAsync();
        }
        catch (Exception ex)
        {
            ReportStatus?.Invoke($"Ошибка выбора папки: {ex.Message}", true);
            return;
        }

        if (IsBusy)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(path))
        {
            AddSelection(MaterialSelection.Folder(path.Trim()));
            ClearStatus();
        }
    }

    [RelayCommand(CanExecute = nameof(CanEditMaterials))]
    private void RemoveChip(MaterialChipViewModel? chip)
    {
        if (chip is not null)
        {
            RemoveSelection(chip.Selection);
        }
    }

    /// <summary>Adds dropped files/folders; unsupported files are reported, not added.</summary>
    public void AddDroppedPaths(IEnumerable<string> paths)
    {
        if (IsBusy)
        {
            return;
        }

        AddPaths(paths, reportUnsupported: true);
    }

    private void AddPaths(IEnumerable<string> paths, bool reportUnsupported)
    {
        var unsupported = new List<string>();
        var addedAny = false;
        foreach (var rawPath in paths ?? [])
        {
            var path = rawPath?.Trim() ?? string.Empty;
            if (path.Length == 0)
            {
                continue;
            }

            if (Directory.Exists(path))
            {
                AddSelection(MaterialSelection.Folder(path));
                addedAny = true;
            }
            else if (File.Exists(path) && IsSupportedMaterialFile(path))
            {
                AddSelection(MaterialSelection.File(path));
                addedAny = true;
            }
            else
            {
                unsupported.Add(Path.GetFileName(path.TrimEnd('/', '\\')));
            }
        }

        if (reportUnsupported && unsupported.Count > 0)
        {
            ReportStatus?.Invoke($"Пропущены неподдерживаемые файлы: {string.Join(", ", unsupported)}", false);
        }
        else if (addedAny)
        {
            // A successful add supersedes an earlier unsupported-files warning.
            ClearStatus();
        }
    }

    private static bool IsSupportedMaterialFile(string path) =>
        MaterialFolderTools.AllowedTextExtensions.Contains(
            Path.GetExtension(path),
            StringComparer.OrdinalIgnoreCase);

    private void OnBuiltInOptionChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BuiltInMaterialOptionViewModel.IsSelected)
            || sender is not BuiltInMaterialOptionViewModel option)
        {
            return;
        }

        var present = ContainsBuiltIn(option.PackId);
        if (IsBusy)
        {
            // Edits are ignored while busy; revert the toggle so the UI and
            // the selections stay in agreement.
            option.IsSelected = present;
            return;
        }

        if (option.IsSelected && !present)
        {
            AddSelection(MaterialSelection.BuiltIn(option.PackId));
            ClearStatus();
        }
        else if (!option.IsSelected && present)
        {
            RemoveSelection(MaterialSelection.BuiltIn(option.PackId));
        }
    }

    private void ClearStatus() => ReportStatus?.Invoke(string.Empty, false);

    private bool ContainsBuiltIn(string packId) =>
        _selections.Any(selection =>
            selection.Kind == MaterialSelectionKind.BuiltInPack
            && string.Equals(selection.Value, packId, StringComparison.OrdinalIgnoreCase));

    private void AddSelection(MaterialSelection selection)
    {
        var normalized = MaterialSelection.NormalizeList([selection]);
        if (normalized.Count == 0)
        {
            return;
        }

        var candidate = normalized[0];
        if (_selections.Any(existing => SameSelection(existing, candidate)))
        {
            return;
        }

        _selections.Add(candidate);
        SyncBuiltInOptions();
        RebuildChips();
    }

    private void RemoveSelection(MaterialSelection selection)
    {
        var removed = _selections.RemoveAll(existing => SameSelection(existing, selection));
        if (removed > 0)
        {
            SyncBuiltInOptions();
            RebuildChips();
            ClearStatus();
        }
    }

    private void SyncBuiltInOptions()
    {
        foreach (var option in BuiltInOptions)
        {
            // The change handler is idempotent: the flag already matches _selections here.
            option.IsSelected = ContainsBuiltIn(option.PackId);
        }
    }

    private void RebuildChips()
    {
        SelectedChips.Clear();
        foreach (var selection in _selections)
        {
            var captured = selection;
            SelectedChips.Add(new MaterialChipViewModel(captured, () =>
            {
                if (!IsBusy)
                {
                    RemoveSelection(captured);
                }
            }, () => !IsBusy));
        }

        HasSelectedMaterials = SelectedChips.Count > 0;
    }

    private static bool SameSelection(MaterialSelection left, MaterialSelection right)
    {
        if (left.Kind != right.Kind)
        {
            return false;
        }

        return left.Kind == MaterialSelectionKind.BuiltInPack
            ? string.Equals(left.Value.Trim(), right.Value.Trim(), StringComparison.OrdinalIgnoreCase)
            : MaterialSelection.PathsEqual(left.Value, right.Value);
    }

    private bool CanEditMaterials() => !IsBusy;

    partial void OnIsBusyChanged(bool value)
    {
        foreach (var chip in SelectedChips)
        {
            chip.NotifyRemoveCanExecuteChanged();
        }
    }
}

