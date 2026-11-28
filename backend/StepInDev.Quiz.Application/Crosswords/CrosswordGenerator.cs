using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public static class CrosswordGenerator
{
    private sealed class WordSlot(string answer, string clue)
    {
        public string Answer { get; } = answer;
        public string Clue { get; } = clue;
        public int Row { get; set; }
        public int Column { get; set; }
        public CrosswordDirection Direction { get; set; }
        public bool Placed { get; set; }
    }

    private sealed class GridState
    {
        private readonly Dictionary<(int Row, int Column), char> _cells = new();

        public int Count => _cells.Count;

        public bool TryGet(int row, int column, out char letter) =>
            _cells.TryGetValue((row, column), out letter);

        public void Set(int row, int column, char letter) =>
            _cells[(row, column)] = letter;

        public Dictionary<(int Row, int Column), char> Cells => _cells;

        public void GetBounds(out int minRow, out int maxRow, out int minCol, out int maxCol)
        {
            minRow = int.MaxValue;
            maxRow = int.MinValue;
            minCol = int.MaxValue;
            maxCol = int.MinValue;
            foreach (var ((row, column), _) in Cells)
            {
                if (row < minRow)
                {
                    minRow = row;
                }

                if (row > maxRow)
                {
                    maxRow = row;
                }

                if (column < minCol)
                {
                    minCol = column;
                }

                if (column > maxCol)
                {
                    maxCol = column;
                }
            }
        }

        public (int Rows, int Columns) Size()
        {
            if (_cells.Count == 0)
            {
                return (0, 0);
            }

            GetBounds(out var minRow, out var maxRow, out var minCol, out var maxCol);
            return (maxRow - minRow + 1, maxCol - minCol + 1);
        }
    }

    private readonly record struct Candidate(
        int Row,
        int Column,
        CrosswordDirection Direction,
        int Crossings,
        int Area,
        int Squareness);

    public static CrosswordGenerationResult Generate(IReadOnlyList<CrosswordEntry> entries, Random random)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(random);

        if (entries.Count == 0)
        {
            return new CrosswordGenerationResult(CrosswordLayout.FromPlacements(0, 0, []), []);
        }

        IReadOnlyList<WordSlot> bestSlots = Array.Empty<WordSlot>();
        var bestGrid = new GridState();
        var bestPlaced = -1;
        var bestCrossings = -1;
        var bestArea = int.MaxValue;

        for (var attempt = 0; attempt < CrosswordLimits.GenerationAttempts; attempt++)
        {
            var slots = CreateSlots(entries, random, attempt);
            var grid = new GridState();
            PlaceFirst(slots[0], grid);

            var crossings = 0;
            for (var index = 1; index < slots.Count; index++)
            {
                var candidates = FindCandidates(slots[index], grid);
                if (candidates.Count == 0)
                {
                    continue;
                }

                var best = PickBestCandidate(candidates, random);
                PlaceWord(slots[index], best.Row, best.Column, best.Direction, grid);
                crossings += best.Crossings;
            }

            var placed = slots.Count(slot => slot.Placed);
            var (rows, columns) = grid.Size();
            var area = rows * columns;
            if (IsBetter(placed, crossings, area, bestPlaced, bestCrossings, bestArea))
            {
                bestPlaced = placed;
                bestCrossings = crossings;
                bestArea = area;
                bestSlots = slots;
                bestGrid = grid;
            }
        }

        return BuildLayout(bestSlots, bestGrid, entries);
    }

    private static List<WordSlot> CreateSlots(
        IReadOnlyList<CrosswordEntry> entries,
        Random random,
        int attempt)
    {
        var slots = entries
            .Select(entry => new WordSlot(entry.Answer, entry.Clue))
            .OrderByDescending(slot => slot.Answer.Length)
            .ThenBy(slot => slot.Answer, StringComparer.Ordinal)
            .ToList();

        if (attempt == 0 || slots.Count <= 1)
        {
            return slots;
        }

        // Keep the longest word first so the seed is stable; shuffle the rest.
        for (var index = slots.Count - 1; index > 1; index--)
        {
            var swapIndex = random.Next(1, index + 1);
            (slots[index], slots[swapIndex]) = (slots[swapIndex], slots[index]);
        }

        return slots;
    }

    private static void PlaceFirst(WordSlot slot, GridState grid)
    {
        PlaceWord(slot, 0, 0, CrosswordDirection.Across, grid);
    }

    private static void PlaceWord(
        WordSlot slot,
        int row,
        int column,
        CrosswordDirection direction,
        GridState grid)
    {
        slot.Row = row;
        slot.Column = column;
        slot.Direction = direction;
        slot.Placed = true;

        for (var index = 0; index < slot.Answer.Length; index++)
        {
            var (r, c) = CellAt(row, column, direction, index);
            grid.Set(r, c, slot.Answer[index]);
        }
    }

    private static List<Candidate> FindCandidates(WordSlot slot, GridState grid)
    {
        var candidates = new List<Candidate>();
        var word = slot.Answer;

        foreach (var ((letterRow, letterCol), letter) in grid.Cells)
        {
            for (var wordIndex = 0; wordIndex < word.Length; wordIndex++)
            {
                if (word[wordIndex] != letter)
                {
                    continue;
                }

                TryAddCandidate(
                    candidates,
                    slot,
                    grid,
                    letterRow,
                    letterCol - wordIndex,
                    CrosswordDirection.Across,
                    wordIndex);
                TryAddCandidate(
                    candidates,
                    slot,
                    grid,
                    letterRow - wordIndex,
                    letterCol,
                    CrosswordDirection.Down,
                    wordIndex);
            }
        }

        return candidates;
    }

    private static void TryAddCandidate(
        List<Candidate> candidates,
        WordSlot slot,
        GridState grid,
        int row,
        int column,
        CrosswordDirection direction,
        int forcedCrossingIndex)
    {
        if (!CanPlace(slot.Answer, row, column, direction, grid, out var crossings, out var area, out var squareness))
        {
            return;
        }

        // Require at least one real crossing (the letter that prompted this candidate).
        if (crossings == 0)
        {
            return;
        }

        // The forced crossing index must still be a crossing on the grid.
        var (crossRow, crossCol) = CellAt(row, column, direction, forcedCrossingIndex);
        if (!grid.TryGet(crossRow, crossCol, out _))
        {
            return;
        }

        for (var index = 0; index < candidates.Count; index++)
        {
            var existing = candidates[index];
            if (existing.Row == row
                && existing.Column == column
                && existing.Direction == direction)
            {
                return;
            }
        }

        candidates.Add(new Candidate(row, column, direction, crossings, area, squareness));
    }

    private static bool CanPlace(
        string word,
        int row,
        int column,
        CrosswordDirection direction,
        GridState grid,
        out int crossings,
        out int area,
        out int squareness)
    {
        crossings = 0;
        area = 0;
        squareness = 0;

        var before = CellAt(row, column, direction, -1);
        if (grid.TryGet(before.Row, before.Column, out _))
        {
            return false;
        }

        var after = CellAt(row, column, direction, word.Length);
        if (grid.TryGet(after.Row, after.Column, out _))
        {
            return false;
        }

        var minRow = int.MaxValue;
        var maxRow = int.MinValue;
        var minCol = int.MaxValue;
        var maxCol = int.MinValue;
        if (grid.Count > 0)
        {
            grid.GetBounds(out minRow, out maxRow, out minCol, out maxCol);
        }

        for (var index = 0; index < word.Length; index++)
        {
            var (r, c) = CellAt(row, column, direction, index);
            if (grid.TryGet(r, c, out var existing))
            {
                if (existing != word[index])
                {
                    return false;
                }

                // A crossing is one shared cell. Two consecutive existing cells
                // in this direction means we are running along another word
                // (for example FFF then FFF1 on the same line).
                if (index > 0)
                {
                    var previous = CellAt(row, column, direction, index - 1);
                    if (grid.TryGet(previous.Row, previous.Column, out _))
                    {
                        return false;
                    }
                }

                crossings++;
            }
            else
            {
                // New letter cell: perpendicular neighbors must be empty (no side contact).
                var perpA = Perpendicular(r, c, direction, -1);
                var perpB = Perpendicular(r, c, direction, +1);
                if (grid.TryGet(perpA.Row, perpA.Column, out _)
                    || grid.TryGet(perpB.Row, perpB.Column, out _))
                {
                    return false;
                }
            }

            if (r < minRow)
            {
                minRow = r;
            }

            if (r > maxRow)
            {
                maxRow = r;
            }

            if (c < minCol)
            {
                minCol = c;
            }

            if (c > maxCol)
            {
                maxCol = c;
            }
        }

        var rows = maxRow - minRow + 1;
        var columns = maxCol - minCol + 1;
        if (rows > CrosswordLimits.MaxGridSize || columns > CrosswordLimits.MaxGridSize)
        {
            return false;
        }

        area = rows * columns;
        squareness = Math.Abs(rows - columns);
        return true;
    }

    private static Candidate PickBestCandidate(List<Candidate> candidates, Random random)
    {
        candidates.Sort(static (left, right) =>
        {
            var crossings = right.Crossings.CompareTo(left.Crossings);
            if (crossings != 0)
            {
                return crossings;
            }

            var area = left.Area.CompareTo(right.Area);
            if (area != 0)
            {
                return area;
            }

            return left.Squareness.CompareTo(right.Squareness);
        });

        var best = candidates[0];
        var tied = 1;
        for (var index = 1; index < candidates.Count; index++)
        {
            var candidate = candidates[index];
            if (candidate.Crossings != best.Crossings
                || candidate.Area != best.Area
                || candidate.Squareness != best.Squareness)
            {
                break;
            }

            tied++;
        }

        return candidates[random.Next(tied)];
    }

    private static bool IsBetter(
        int placed,
        int crossings,
        int area,
        int bestPlaced,
        int bestCrossings,
        int bestArea)
    {
        if (placed != bestPlaced)
        {
            return placed > bestPlaced;
        }

        if (crossings != bestCrossings)
        {
            return crossings > bestCrossings;
        }

        return area < bestArea;
    }

    private static CrosswordGenerationResult BuildLayout(
        IReadOnlyList<WordSlot> slots,
        GridState grid,
        IReadOnlyList<CrosswordEntry> originalEntries)
    {
        var unplaced = slots
            .Where(slot => !slot.Placed)
            .Select(slot => slot.Answer)
            .OrderBy(answer => answer, StringComparer.Ordinal)
            .ToList();

        if (grid.Count == 0)
        {
            if (unplaced.Count == 0)
            {
                unplaced = originalEntries.Select(entry => entry.Answer).ToList();
            }

            return new CrosswordGenerationResult(CrosswordLayout.FromPlacements(0, 0, []), unplaced);
        }

        grid.GetBounds(out var minRow, out var maxRow, out var minCol, out var maxCol);
        var rows = maxRow - minRow + 1;
        var columns = maxCol - minCol + 1;
        var cells = new char?[rows * columns];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                if (grid.TryGet(minRow + row, minCol + column, out var letter))
                {
                    cells[(row * columns) + column] = letter;
                }
            }
        }

        var starts = new Dictionary<(int Row, int Column), int>();
        var placements = new List<CrosswordPlacement>();
        var nextNumber = 1;

        // Number starts in reading order.
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                if (cells[(row * columns) + column] is null)
                {
                    continue;
                }

                var startsAcross = IsWordStart(cells, rows, columns, row, column, CrosswordDirection.Across);
                var startsDown = IsWordStart(cells, rows, columns, row, column, CrosswordDirection.Down);
                if (!startsAcross && !startsDown)
                {
                    continue;
                }

                starts[(row, column)] = nextNumber++;
            }
        }

        foreach (var slot in slots.Where(slot => slot.Placed))
        {
            var row = slot.Row - minRow;
            var column = slot.Column - minCol;
            var number = starts[(row, column)];
            placements.Add(new CrosswordPlacement(
                number,
                row,
                column,
                slot.Direction,
                slot.Answer,
                slot.Clue));
        }

        var placed = new HashSet<string>(
            placements.Select(placement => CrosswordText.NormalizeAnswer(placement.Answer)),
            StringComparer.Ordinal);
        var entryOrder = originalEntries
            .Select(entry => CrosswordText.NormalizeAnswer(entry.Answer ?? string.Empty))
            .Where(placed.Contains)
            .ToList();
        var layout = CrosswordLayout.FromPlacements(rows, columns, placements, entryOrder);
        return new CrosswordGenerationResult(layout, unplaced);
    }

    private static bool IsWordStart(
        char?[] cells,
        int rows,
        int columns,
        int row,
        int column,
        CrosswordDirection direction)
    {
        var before = CellAt(row, column, direction, -1);
        var hasBefore = InBounds(before.Row, before.Column, rows, columns)
            && cells[(before.Row * columns) + before.Column] is not null;
        if (hasBefore)
        {
            return false;
        }

        var after = CellAt(row, column, direction, 1);
        return InBounds(after.Row, after.Column, rows, columns)
            && cells[(after.Row * columns) + after.Column] is not null;
    }

    private static bool InBounds(int row, int column, int rows, int columns) =>
        row >= 0 && row < rows && column >= 0 && column < columns;

    private static (int Row, int Column) CellAt(
        int row,
        int column,
        CrosswordDirection direction,
        int offset) =>
        direction == CrosswordDirection.Across
            ? (row, column + offset)
            : (row + offset, column);

    private static (int Row, int Column) Perpendicular(
        int row,
        int column,
        CrosswordDirection direction,
        int offset) =>
        direction == CrosswordDirection.Across
            ? (row + offset, column)
            : (row, column + offset);
}
