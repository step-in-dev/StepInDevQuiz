using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Desktop;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class CrosswordViewModel : ViewModelBase
{
    public const double PreviewCellSize = 28;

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
    [NotifyPropertyChangedFor(nameof(PreviewWidth))]
    public partial int GridColumns { get; set; } = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewHeight))]
    public partial int GridRows { get; set; } = 1;

    [ObservableProperty]
    public partial Geometry? CellFillGeometry { get; set; }

    [ObservableProperty]
    public partial Geometry? CellStrokeGeometry { get; set; }

    // +1 so the outer 1px stroke centered on the grid edge is not clipped.
    public double PreviewWidth => (Math.Max(1, GridColumns) * PreviewCellSize) + 1;

    public double PreviewHeight => (Math.Max(1, GridRows) * PreviewCellSize) + 1;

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
        GridRows = Math.Max(1, layout.Rows);
        GridColumns = Math.Max(1, layout.Columns);
        Cells.Clear();

        var startNumbers = new Dictionary<(int Row, int Column), int>();
        foreach (var placement in layout.Across.Concat(layout.Down))
        {
            startNumbers[(placement.Row, placement.Column)] = placement.Number;
        }

        var fill = new StringBuilder();
        var stroke = new StringBuilder();
        for (var row = 0; row < layout.Rows; row++)
        {
            for (var column = 0; column < layout.Columns; column++)
            {
                var letter = layout.GetCell(row, column);
                if (letter is null)
                {
                    continue;
                }

                // Place letters on the integer cell; stroke geometry is offset by 0.5
                // so a 1px line sits on a whole pixel and stays crisp at crossings.
                var left = column * PreviewCellSize;
                var top = row * PreviewCellSize;
                startNumbers.TryGetValue((row, column), out var number);
                Cells.Add(new CrosswordCellViewModel(
                    letter.Value,
                    number > 0 ? number : null,
                    left,
                    top));

                AppendCellRect(fill, left, top, PreviewCellSize);
                AppendCellEdges(stroke, layout, row, column, left + 0.5, top + 0.5);
            }
        }

        CellFillGeometry = Geometry.Parse(fill.ToString());
        CellStrokeGeometry = Geometry.Parse(stroke.ToString());
    }

    private static void AppendCellRect(StringBuilder path, double left, double top, double size)
    {
        var right = left + size;
        var bottom = top + size;
        path.Append(CultureInfo.InvariantCulture, $"M {left},{top} H {right} V {bottom} H {left} Z ");
    }

    private static void AppendCellEdges(
        StringBuilder path,
        CrosswordLayout layout,
        int row,
        int column,
        double left,
        double top)
    {
        var right = left + PreviewCellSize;
        var bottom = top + PreviewCellSize;

        // Draw each shared edge once so crossings stay a single straight line.
        if (!HasLetter(layout, row - 1, column))
        {
            path.Append(CultureInfo.InvariantCulture, $"M {left},{top} L {right},{top} ");
        }

        if (!HasLetter(layout, row, column - 1))
        {
            path.Append(CultureInfo.InvariantCulture, $"M {left},{top} L {left},{bottom} ");
        }

        path.Append(CultureInfo.InvariantCulture, $"M {right},{top} L {right},{bottom} ");
        path.Append(CultureInfo.InvariantCulture, $"M {left},{bottom} L {right},{bottom} ");
    }

    private static bool HasLetter(CrosswordLayout layout, int row, int column) =>
        row >= 0
        && row < layout.Rows
        && column >= 0
        && column < layout.Columns
        && layout.GetCell(row, column) is not null;

    private void ClearLayout()
    {
        _layout = null;
        HasLayout = false;
        GridRows = 1;
        GridColumns = 1;
        Cells.Clear();
        CellFillGeometry = null;
        CellStrokeGeometry = null;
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
