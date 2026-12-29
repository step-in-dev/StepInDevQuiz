using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using StepInDev.Quiz.Application;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.ViewModels;

public static class ShellDialogs
{
    public static async Task OpenUriAsync(string url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            throw new InvalidOperationException("Некорректный адрес.");
        }

        var owner = GetOwnerWindow();
        var launcher = TopLevel.GetTopLevel(owner)?.Launcher
            ?? throw new InvalidOperationException("Не удалось открыть браузер.");
        await launcher.LaunchUriAsync(uri);
    }

    public static async Task<bool> CopyTextToClipboardAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var owner = GetOwnerWindow();
        var clipboard = TopLevel.GetTopLevel(owner)?.Clipboard;
        if (clipboard is null)
        {
            return false;
        }

        await clipboard.SetTextAsync(text);
        return true;
    }

    public static async Task<string?> PickOpenImagePathAsync()
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Выбор изображения",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Изображения")
                {
                    Patterns = ["*.png", "*.jpg", "*.jpeg", "*.gif", "*.bmp", "*.webp"]
                }
            ]
        });

        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public static async Task<string?> PickSavePackagePathAsync(string suggestedFileName)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Экспорт тестов",
            SuggestedFileName = suggestedFileName,
            DefaultExtension = "sidquiz",
            FileTypeChoices =
            [
                new FilePickerFileType("Пакет StepInDev Quiz")
                {
                    Patterns = ["*.sidquiz"]
                }
            ]
        });

        return file?.TryGetLocalPath();
    }

    public static async Task<string?> PickSaveDocxPathAsync(string suggestedFileName)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Экспорт в Word",
            SuggestedFileName = suggestedFileName,
            DefaultExtension = "docx",
            FileTypeChoices =
            [
                new FilePickerFileType("Документ Word")
                {
                    Patterns = ["*.docx"]
                }
            ]
        });

        return file?.TryGetLocalPath();
    }

    public static async Task<string?> PickOpenPackagePathAsync()
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Импорт тестов",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Пакет StepInDev Quiz")
                {
                    Patterns = ["*.sidquiz"]
                }
            ]
        });

        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public static async Task<string?> PickSaveCrosswordPackagePathAsync(string suggestedFileName)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Экспорт кроссвордов",
            SuggestedFileName = suggestedFileName,
            DefaultExtension = "sidcross",
            FileTypeChoices =
            [
                new FilePickerFileType("Пакет StepInDev кроссвордов")
                {
                    Patterns = ["*.sidcross"]
                }
            ]
        });

        return file?.TryGetLocalPath();
    }

    public static async Task<string?> PickOpenTxtPathAsync()
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Импорт текста",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Текстовый файл")
                {
                    Patterns = ["*.txt"]
                }
            ]
        });

        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public static async Task<string?> PickSaveTxtPathAsync(string suggestedFileName)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Экспорт в .txt",
            SuggestedFileName = suggestedFileName,
            DefaultExtension = "txt",
            FileTypeChoices =
            [
                new FilePickerFileType("Текстовый файл")
                {
                    Patterns = ["*.txt"]
                }
            ]
        });

        return file?.TryGetLocalPath();
    }

    public static async Task<string?> PickOpenCrosswordPackagePathAsync()
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Импорт кроссвордов",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Пакет StepInDev кроссвордов")
                {
                    Patterns = ["*.sidcross"]
                }
            ]
        });

        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public static async Task<string?> PickFolderAsync(Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Папка с материалами",
            AllowMultiple = false
        });

        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    public static async Task<IReadOnlyList<string>> PickMaterialFilesAsync(Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var patterns = MaterialFolderTools.AllowedTextExtensions
            .Select(extension => $"*{extension}")
            .ToList();
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Файлы материалов",
            AllowMultiple = true,
            FileTypeFilter =
            [
                new FilePickerFileType("Текстовые файлы")
                {
                    Patterns = patterns
                }
            ]
        });

        return files
            .Select(file => file.TryGetLocalPath())
            .Where(path => path is not null)
            .Select(path => path!)
            .ToList();
    }

    /// <summary>Wires native file/folder pickers into a generation dialog's material picker.</summary>
    public static void BindMaterialPickers(LlmGenerationDialogViewModel viewModel, Window owner)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(owner);
        viewModel.Materials.PickFilesAsync = () => PickMaterialFilesAsync(owner);
        viewModel.Materials.PickFolderAsync = () => PickFolderAsync(owner);
    }

    public static Task<string?> PromptTextAsync(
        string title,
        string message,
        string initialText,
        string placeholder) =>
        PromptTextAsync(title, message, initialText, placeholder, maxLength: 0);

    public static async Task<string?> PromptTextAsync(
        string title,
        string message,
        string initialText,
        string placeholder,
        int maxLength,
        bool allowEmpty = false)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var window = new TextPromptWindow
        {
            Title = title,
            Message = message,
            Text = initialText,
            Placeholder = placeholder,
            MaxLength = maxLength,
            AllowEmpty = allowEmpty
        };
        return await window.ShowDialog<string?>(owner);
    }

    public static async Task<bool> ConfirmAsync(string title, string message)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return false;
        }

        return await ConfirmAsync(owner, title, message);
    }

    public static async Task<bool> ConfirmAsync(Window owner, string title, string message)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var window = new ConfirmWindow
        {
            Title = title,
            Message = message
        };
        return await window.ShowDialog<bool>(owner);
    }

    public static async Task ShowMessageAsync(string title, string message)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return;
        }

        var window = new MessageWindow
        {
            Title = title,
            Message = message
        };
        await window.ShowDialog(owner);
    }

    public static async Task<QuizPackageImportSelection?> ShowImportPackageAsync(
        QuizPackageDocument document,
        PackageImportAnalysis analysis,
        string? fileName = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(analysis);

        var entryByIndex = analysis.Entries.ToDictionary(entry => entry.Index);
        var items = (document.Quizzes ?? [])
            .Select((entry, index) => MapImportItem(
                index,
                string.IsNullOrWhiteSpace(entry.Title) ? "Без названия" : entry.Title,
                entry.Questions?.Count ?? 0,
                entry.FolderName,
                entryByIndex))
            .ToList();
        var selection = await ShowImportPackageCoreAsync(
            "Импорт тестов",
            "Выберите тесты и папки для импорта",
            document.Folders ?? [],
            items,
            analysis.ExistingFolderNames,
            new ImportPackageMetadata(fileName, document.PackageTitle, document.PackageVersion, document.ExportedAt));
        return selection is null
            ? null
            : new QuizPackageImportSelection(
                selection.Choices.Select(choice => choice.Index).ToList(),
                selection.FolderNames,
                selection.Choices);
    }

    public static async Task<CrosswordPackageImportSelection?> ShowImportCrosswordPackageAsync(
        CrosswordPackageDocument document,
        PackageImportAnalysis analysis,
        string? fileName = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(analysis);

        var entryByIndex = analysis.Entries.ToDictionary(entry => entry.Index);
        var items = (document.Crosswords ?? [])
            .Select((entry, index) => MapImportItem(
                index,
                CrosswordText.DisplayTitle(entry.Title),
                entry.Placements?.Count ?? 0,
                entry.FolderName,
                entryByIndex))
            .ToList();
        var selection = await ShowImportPackageCoreAsync(
            "Импорт кроссвордов",
            "Выберите кроссворды и папки для импорта",
            document.Folders ?? [],
            items,
            analysis.ExistingFolderNames,
            new ImportPackageMetadata(fileName, document.PackageTitle, document.PackageVersion, document.ExportedAt));
        return selection is null
            ? null
            : new CrosswordPackageImportSelection(
                selection.Choices.Select(choice => choice.Index).ToList(),
                selection.FolderNames,
                selection.Choices);
    }

    private static ImportPackageItem MapImportItem(
        int index,
        string title,
        int itemCount,
        string? folderName,
        Dictionary<int, PackageImportEntryAnalysis> entryByIndex)
    {
        return entryByIndex.TryGetValue(index, out var entryAnalysis)
            ? new ImportPackageItem(
                index,
                title,
                itemCount,
                folderName,
                entryAnalysis.Status,
                entryAnalysis.OverwriteTargetId,
                entryAnalysis.TargetHasAttempts)
            : new ImportPackageItem(index, title, itemCount, folderName);
    }

    private static async Task<ImportPackageSelection?> ShowImportPackageCoreAsync(
        string windowTitle,
        string headerText,
        IReadOnlyList<string> folders,
        IReadOnlyList<ImportPackageItem> items,
        IReadOnlySet<string> existingFolderNames,
        ImportPackageMetadata? packageMetadata = null)
    {
        var owner = GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var viewModel = new ImportPackageViewModel(
            windowTitle,
            headerText,
            folders,
            items,
            existingFolderNames,
            packageMetadata);
        var window = new ImportPackageWindow
        {
            DataContext = viewModel
        };
        ImportPackageSelection? selection = null;
        viewModel.CloseRequested = result =>
        {
            selection = result;
            window.Close();
        };
        await window.ShowDialog(owner);
        return selection;
    }

    public static Window? GetOwnerWindow()
    {
        return Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;
    }
}
