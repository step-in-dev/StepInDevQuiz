using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Desktop;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class CrosswordViewModel : ViewModelBase
{
    private CrosswordLayout? _layout;
    private readonly Func<Random> _randomFactory;

    public CrosswordViewModel()
        : this(static () => Random.Shared)
    {
    }

    public CrosswordViewModel(MainViewModel shell)
        : this(static () => Random.Shared)
    {
        ArgumentNullException.ThrowIfNull(shell);
    }

    public CrosswordViewModel(Func<Random> randomFactory)
    {
        ArgumentNullException.ThrowIfNull(randomFactory);
        _randomFactory = randomFactory;
    }

    public Action? CloseRequested { get; set; }

    public Func<string, Task<string?>>? PickSaveDocxPathAsync { get; set; }

    [ObservableProperty]
    public partial string Title { get; set; } = "Кроссворд";

    [ObservableProperty]
    public partial string InputText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsStatusError { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportDocxCommand))]
    public partial bool HasLayout { get; set; }

    [ObservableProperty]
    public partial int GridColumns { get; set; } = 1;

    public ObservableCollection<CrosswordCellViewModel> Cells { get; } = [];

    public string LimitsHint { get; } =
        $"До {CrosswordLimits.MaxWords} слов, длина слова {CrosswordLimits.MinWordLength}–{CrosswordLimits.MaxWordLength} букв, описание до {CrosswordLimits.MaxClueLength} символов.";

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke();

    [RelayCommand]
    private void Generate()
    {
        try
        {
            var parsed = CrosswordInputParser.Parse(InputText);
            if (parsed.Errors.Count > 0)
            {
                ClearLayout();
                SetStatus(string.Join(Environment.NewLine, parsed.Errors), isError: true);
                return;
            }

            if (parsed.Entries.Count > CrosswordLimits.MaxWords)
            {
                ClearLayout();
                SetStatus(
                    $"Слишком много слов — максимум {CrosswordLimits.MaxWords}.",
                    isError: true);
                return;
            }

            var layout = CrosswordGenerator.Generate(parsed.Entries, _randomFactory());
            ApplyLayout(layout);
            SetStatus(FormatStatus(layout, parsed.Entries.Count), isError: false);
        }
        catch (Exception ex)
        {
            ClearLayout();
            SetStatus(ExceptionText.Format(ex), isError: true);
        }
    }

    [RelayCommand(CanExecute = nameof(HasLayout))]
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

    private void ApplyLayout(CrosswordLayout layout)
    {
        _layout = layout;
        HasLayout = layout.Rows > 0 && layout.Columns > 0;
        GridColumns = Math.Max(1, layout.Columns);
        Cells.Clear();

        var startNumbers = new Dictionary<(int Row, int Column), int>();
        foreach (var placement in layout.Across.Concat(layout.Down))
        {
            startNumbers[(placement.Row, placement.Column)] = placement.Number;
        }

        for (var row = 0; row < layout.Rows; row++)
        {
            for (var column = 0; column < layout.Columns; column++)
            {
                var letter = layout.GetCell(row, column);
                startNumbers.TryGetValue((row, column), out var number);
                Cells.Add(new CrosswordCellViewModel(
                    letter,
                    number > 0 ? number : null,
                    showLetter: true));
            }
        }
    }

    private void ClearLayout()
    {
        _layout = null;
        HasLayout = false;
        GridColumns = 1;
        Cells.Clear();
    }

    private static string FormatStatus(CrosswordLayout layout, int totalWords)
    {
        var placed = layout.PlacedCount;
        var status = $"Размещено {placed} из {totalWords} слов.";
        if (layout.Unplaced.Count > 0)
        {
            status += " Не удалось разместить: " + string.Join(", ", layout.Unplaced) + ".";
        }

        return status;
    }

    private string DisplayTitle()
    {
        var trimmed = Title.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? "Кроссворд" : trimmed;
    }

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
