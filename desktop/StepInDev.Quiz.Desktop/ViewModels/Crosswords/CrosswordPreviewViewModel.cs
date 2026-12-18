using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class CrosswordPreviewViewModel : ViewModelBase
{
    public const double CellSize = 28;

    [ObservableProperty]
    public partial bool HasLayout { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewWidth))]
    public partial int GridColumns { get; set; } = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewHeight))]
    public partial int GridRows { get; set; } = 1;

    [ObservableProperty]
    public partial string? CellFillPath { get; set; }

    [ObservableProperty]
    public partial string? CellStrokePath { get; set; }

    // +1 so the outer 1px stroke centered on the grid edge is not clipped.
    public double PreviewWidth => (Math.Max(1, GridColumns) * CellSize) + 1;

    public double PreviewHeight => (Math.Max(1, GridRows) * CellSize) + 1;

    public ObservableCollection<CrosswordCellViewModel> Cells { get; } = [];

    public void ApplyLayout(CrosswordLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);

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
                var left = column * CellSize;
                var top = row * CellSize;
                startNumbers.TryGetValue((row, column), out var number);
                Cells.Add(new CrosswordCellViewModel(
                    letter.Value,
                    number > 0 ? number : null,
                    left,
                    top));

                AppendCellRect(fill, left, top, CellSize);
                AppendCellEdges(stroke, layout, row, column, left + 0.5, top + 0.5);
            }
        }

        CellFillPath = fill.Length == 0 ? null : fill.ToString();
        CellStrokePath = stroke.Length == 0 ? null : stroke.ToString();
    }

    public void Clear()
    {
        HasLayout = false;
        GridRows = 1;
        GridColumns = 1;
        Cells.Clear();
        CellFillPath = null;
        CellStrokePath = null;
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
        var right = left + CellSize;
        var bottom = top + CellSize;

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
        IsInBounds(layout, row, column) && layout.GetCell(row, column) is not null;

    private static bool IsInBounds(CrosswordLayout layout, int row, int column) =>
        (uint)row < (uint)layout.Rows && (uint)column < (uint)layout.Columns;
}
