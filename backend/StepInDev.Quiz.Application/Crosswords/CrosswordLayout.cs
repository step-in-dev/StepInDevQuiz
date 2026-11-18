namespace StepInDev.Quiz.Application.Crosswords;

public enum CrosswordDirection
{
    Across,
    Down
}

public sealed record CrosswordPlacement(
    int Number,
    int Row,
    int Column,
    CrosswordDirection Direction,
    string Answer,
    string Clue);

public sealed class CrosswordLayout
{
    public CrosswordLayout(
        int rows,
        int columns,
        IReadOnlyList<char?> cells,
        IReadOnlyList<CrosswordPlacement> across,
        IReadOnlyList<CrosswordPlacement> down,
        IReadOnlyList<string> unplaced)
    {
        if (rows < 0 || columns < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rows));
        }

        ArgumentNullException.ThrowIfNull(cells);
        ArgumentNullException.ThrowIfNull(across);
        ArgumentNullException.ThrowIfNull(down);
        ArgumentNullException.ThrowIfNull(unplaced);

        if (cells.Count != rows * columns)
        {
            throw new ArgumentException("Размер сетки не совпадает с числом ячеек.", nameof(cells));
        }

        Rows = rows;
        Columns = columns;
        Cells = cells;
        Across = across;
        Down = down;
        Unplaced = unplaced;
    }

    public int Rows { get; }

    public int Columns { get; }

    public IReadOnlyList<char?> Cells { get; }

    public IReadOnlyList<CrosswordPlacement> Across { get; }

    public IReadOnlyList<CrosswordPlacement> Down { get; }

    public IReadOnlyList<string> Unplaced { get; }

    public char? GetCell(int row, int column)
    {
        if (row < 0 || row >= Rows || column < 0 || column >= Columns)
        {
            throw new ArgumentOutOfRangeException(nameof(row));
        }

        return Cells[(row * Columns) + column];
    }

    public int PlacedCount => Across.Count + Down.Count;
}
