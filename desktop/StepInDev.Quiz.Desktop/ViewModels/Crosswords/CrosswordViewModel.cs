using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Desktop;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class CrosswordViewModel : ViewModelBase
{
    internal const string WordsChangedStatus = "Список слов изменился — нажмите «Сгенерировать».";

    internal const string UnplacedSaveConfirmTitle = "Сохранить";

    private CrosswordLayout? _layout;
    private IReadOnlyList<string> _unplaced = [];
    private readonly Func<Random> _randomFactory;
    private readonly MainViewModel? _shell;
    private readonly Guid? _folderId;
    private readonly Guid? _existingId;
    private bool _suppressInputInvalidation;

    public CrosswordViewModel()
        : this(static () => Random.Shared)
    {
    }

    public CrosswordViewModel(MainViewModel shell, Guid? folderId = null, CrosswordDetails? existing = null)
        : this(shell, folderId, static () => Random.Shared, existing)
    {
    }

    public CrosswordViewModel(MainViewModel shell, Guid? folderId, Func<Random> randomFactory)
        : this(shell, folderId, randomFactory, existing: null)
    {
    }

    public CrosswordViewModel(
        MainViewModel shell,
        Guid? folderId,
        Func<Random> randomFactory,
        CrosswordDetails? existing)
        : this(randomFactory)
    {
        ArgumentNullException.ThrowIfNull(shell);
        _shell = shell;
        _folderId = folderId;
        PickSaveDocxPathAsync = ShellDialogs.PickSaveDocxPathAsync;
        if (existing is null)
        {
            return;
        }

        _suppressInputInvalidation = true;
        try
        {
            _existingId = existing.Id;
            Title = existing.Title;
            ApplyLayout(existing.Layout, []);
            InputText = CrosswordInputParser.FormatLayout(existing.Layout);
        }
        finally
        {
            _suppressInputInvalidation = false;
        }
    }

    public CrosswordViewModel(Func<Random> randomFactory)
    {
        ArgumentNullException.ThrowIfNull(randomFactory);
        _randomFactory = randomFactory;
        Preview = new CrosswordPreviewViewModel();
    }

    public Action? CloseRequested { get; set; }

    public Func<string, Task<string?>>? PickSaveDocxPathAsync { get; set; }

    public Func<bool, Task<GeneratedCrosswordWords?>>? ShowGenerateWordsDialogAsync { get; set; }

    public Func<IReadOnlyList<string>, IReadOnlyList<CrosswordEntry>, Task<GeneratedCrosswordWords?>>? ShowGenerateCluesDialogAsync { get; set; }

    internal Func<string, string, Task<bool>> ConfirmAsync { get; set; } = ShellDialogs.ConfirmAsync;

    public Guid? SavedId { get; private set; }

    public CrosswordPreviewViewModel Preview { get; }

    [ObservableProperty]
    public partial string Title { get; set; } = "Кроссворд";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    [NotifyCanExecuteChangedFor(nameof(GenerateCluesCommand))]
    public partial string InputText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsStatusError { get; set; }

    public bool HasStatus => Status.Length > 0;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportDocxCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool HasLayout { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportDocxCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool InputMatchesLayout { get; set; }

    public ObservableCollection<CrosswordCellViewModel> Cells => Preview.Cells;

    internal IReadOnlyList<string> Unplaced => _unplaced;

    public string LimitsHint { get; } =
        $"До {CrosswordLimits.MaxWords} слов, длина слова {CrosswordLimits.MinWordLength}–{CrosswordLimits.MaxWordLength} символов (буквы, цифры, дефис и апостроф), описание до {CrosswordLimits.MaxClueLength} символов.";

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke();

    [RelayCommand]
    private async Task GenerateWordsAndCluesAsync()
    {
        var show = ShowGenerateWordsDialogAsync;
        if (show is null)
        {
            return;
        }

        try
        {
            var generated = await show(!string.IsNullOrWhiteSpace(InputText));
            if (generated is null)
            {
                return;
            }

            ApplyGeneratedWords(generated);
        }
        catch (Exception ex)
        {
            SetStatus(ExceptionText.Format(ex), isError: true);
        }
    }

    [RelayCommand(CanExecute = nameof(CanGenerateClues))]
    private async Task GenerateCluesAsync()
    {
        var inspection = CrosswordInputParser.InspectForClueFill(InputText);
        if (inspection.Errors.Count > 0)
        {
            SetStatus(string.Join(Environment.NewLine, inspection.Errors), isError: true);
            return;
        }

        if (inspection.WordsNeedingClue.Count == 0)
        {
            return;
        }

        var show = ShowGenerateCluesDialogAsync;
        if (show is null)
        {
            return;
        }

        try
        {
            var generated = await show(inspection.WordsNeedingClue, inspection.FilledEntries);
            if (generated is null)
            {
                return;
            }

            ApplyGeneratedClues(generated.Entries);
        }
        catch (Exception ex)
        {
            SetStatus(ExceptionText.Format(ex), isError: true);
        }
    }

    [RelayCommand(CanExecute = nameof(CanGenerate))]
    private void Generate()
    {
        try
        {
            var parsed = CrosswordInputParser.Parse(InputText);
            if (parsed.Errors.Count > 0)
            {
                if (_layout is not null)
                {
                    InputMatchesLayout = false;
                }

                SetStatus(string.Join(Environment.NewLine, parsed.Errors), isError: true);
                return;
            }

            var generated = CrosswordGenerator.Generate(parsed.Entries, _randomFactory());
            ApplyLayout(generated.Layout, generated.Unplaced);
            SetStatus(
                FormatPlacementStatus(generated.Layout.PlacedCount, generated.Unplaced),
                isError: false);
        }
        catch (Exception ex)
        {
            ClearLayout();
            SetStatus(ExceptionText.Format(ex), isError: true);
        }
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (_layout is not { } layout || _shell is null)
        {
            return;
        }

        if (_unplaced.Count > 0 &&
            !await ConfirmAsync(UnplacedSaveConfirmTitle, FormatUnplacedSaveConfirm(_unplaced)))
        {
            return;
        }

        try
        {
            if (_existingId is Guid existingId)
            {
                await _shell.Services.For<ICrosswordService>().UseAsync(service =>
                    service.Update(existingId, Title, layout));
                SavedId = existingId;
            }
            else
            {
                var id = await _shell.Services.For<ICrosswordService>().UseAsync(service =>
                    service.Create(Title, _folderId, layout));
                SavedId = id;
            }

            CloseRequested?.Invoke();
        }
        catch (Exception ex)
        {
            SetStatus(ExceptionText.Format(ex), isError: true);
        }
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportDocxAsync()
    {
        if (_layout is null)
        {
            return;
        }

        try
        {
            var pick = PickSaveDocxPathAsync;
            if (pick is null)
            {
                SetStatus("Не удалось открыть диалог сохранения.", isError: true);
                return;
            }

            var path = await pick(SuggestFileName());
            if (path is null)
            {
                return;
            }

            var bytes = CrosswordDocxWriter.Write(_layout, Title);
            await File.WriteAllBytesAsync(path, bytes);
            SetStatus($"Экспортировано в Word: «{DisplayTitle()}».", isError: false);
        }
        catch (Exception ex)
        {
            SetStatus(ExceptionText.Format(ex), isError: true);
        }
    }

    partial void OnInputTextChanged(string value)
    {
        if (_suppressInputInvalidation)
        {
            return;
        }

        var parsed = CrosswordInputParser.Parse(value);
        if (parsed.Errors.Count > 0)
        {
            if (_layout is not null)
            {
                InputMatchesLayout = false;
            }

            if (_layout is null && string.IsNullOrWhiteSpace(value))
            {
                Status = string.Empty;
                IsStatusError = false;
                return;
            }

            SetStatus(string.Join(Environment.NewLine, parsed.Errors), isError: true);
            return;
        }

        if (_layout is null)
        {
            if (IsStatusError)
            {
                Status = string.Empty;
                IsStatusError = false;
            }

            return;
        }

        if (_layout.HasSameAnswers(parsed.Entries))
        {
            _layout = _layout.WithClues(parsed.Entries);
            _unplaced = [];
            InputMatchesLayout = true;
            Status = string.Empty;
            IsStatusError = false;
            return;
        }

        if (_layout.ContainsAnswers(parsed.Entries) && UnplacedMatchExtras(parsed.Entries))
        {
            _layout = _layout.WithClues(PlacedEntries(parsed.Entries));
            InputMatchesLayout = true;
            SetStatus(FormatPlacementStatus(_layout.PlacedCount, _unplaced), isError: false);
            return;
        }

        ClearLayout();
        SetStatus(WordsChangedStatus, isError: false);
    }

    private bool CanSave() => HasLayout && InputMatchesLayout && _shell is not null;

    private bool CanExport() => HasLayout && InputMatchesLayout;

    private bool UnplacedMatchExtras(IReadOnlyList<CrosswordEntry> entries)
    {
        if (_layout is null)
        {
            return false;
        }

        var extras = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            extras.Add(CrosswordText.NormalizeAnswer(entry.Answer ?? string.Empty));
        }

        foreach (var placement in _layout.Placements)
        {
            extras.Remove(placement.Answer);
        }

        return extras.SetEquals(_unplaced);
    }

    private bool CanGenerate() => CrosswordInputParser.Parse(InputText).Errors.Count == 0;

    private bool CanGenerateClues()
    {
        var inspection = CrosswordInputParser.InspectForClueFill(InputText);
        return inspection.Errors.Count == 0 && inspection.WordsNeedingClue.Count > 0;
    }

    private void ApplyGeneratedWords(GeneratedCrosswordWords generated)
    {
        InputText = CrosswordInputParser.FormatEntries(generated.Entries);
        if (CrosswordText.IsDefaultTitle(Title) && !string.IsNullOrWhiteSpace(generated.Title))
        {
            Title = generated.Title.Trim();
        }

        Generate();
    }

    private void ApplyGeneratedClues(IReadOnlyList<CrosswordEntry> clues)
    {
        InputText = CrosswordInputParser.MergeGeneratedClues(InputText, clues);
        if (!HasLayout)
        {
            Generate();
        }
    }

    private void ApplyLayout(CrosswordLayout layout, IReadOnlyList<string> unplaced)
    {
        _layout = layout;
        _unplaced = unplaced;
        HasLayout = layout.Rows > 0 && layout.Columns > 0;
        InputMatchesLayout = HasLayout;
        Preview.ApplyLayout(layout);
    }

    private void ClearLayout()
    {
        _layout = null;
        _unplaced = [];
        HasLayout = false;
        InputMatchesLayout = false;
        Preview.Clear();
    }

    private List<CrosswordEntry> PlacedEntries(IReadOnlyList<CrosswordEntry> entries)
    {
        if (_layout is null)
        {
            return [];
        }

        var remaining = new HashSet<string>(
            _layout.Placements.Select(placement => placement.Answer),
            StringComparer.Ordinal);
        var placed = new List<CrosswordEntry>(remaining.Count);
        foreach (var entry in entries)
        {
            var answer = CrosswordText.NormalizeAnswer(entry.Answer ?? string.Empty);
            if (remaining.Remove(answer))
            {
                placed.Add(entry);
            }
        }

        return placed;
    }

    private static string FormatPlacementStatus(int placed, IReadOnlyList<string> unplaced)
    {
        var status = $"Размещено {placed} из {placed + unplaced.Count} слов.";
        if (unplaced.Count > 0)
        {
            status += " Не удалось разместить: " + string.Join(", ", unplaced) + ".";
        }

        return status;
    }

    internal static string FormatUnplacedSaveConfirm(IReadOnlyList<string> unplaced) =>
        $"Не удалось разместить: {string.Join(", ", unplaced)}. Эти слова не будут сохранены. Продолжить?";

    private string DisplayTitle() => CrosswordText.DisplayTitle(Title);

    private string SuggestFileName()
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(DisplayTitle().Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            cleaned = "crossword";
        }

        return cleaned + ".docx";
    }

    private void SetStatus(string text, bool isError)
    {
        Status = text;
        IsStatusError = isError;
    }
}
