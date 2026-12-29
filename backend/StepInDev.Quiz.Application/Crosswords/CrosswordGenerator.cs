using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public static partial class CrosswordGenerator
{
    private const int TopLayoutPoolSize = 8;
    private const int SingleCrossingTopK = 4;
    private const int LnsIterations = 32;
    private const int LnsIdleStop = 12;
    private const int HillClimbMaxPasses = 6;
    private const int RipUpFirstWordCandidates = 6;
    private const int RepairTopMoves = 10;
    private const int RelocateTopK = 6;
    private const int PairSampleRetries = 48;
    private const int ClusterCutSamples = 8;
    private const int WeaveAreaSlack = 12;
    private const int WeaveSquarenessSlack = 2;
    private const int RecenterMargin = CrosswordLimits.MaxWordLength;
    private const int SeedRow = CrosswordLimits.MaxGridSize;
    private const int SeedColumn = CrosswordLimits.MaxGridSize;

    private enum ConstructiveStrategy
    {
        Deterministic,
        HardestFirst,
        WeaveAware,
        Shuffled
    }

    private enum SearchMove
    {
        Failed,
        Better,
        Sideways
    }

    private readonly record struct CellPlacement(int Row, int Column, CrosswordDirection Direction);

    private readonly record struct PlacementMetrics(int Crossings, int Area, int Squareness);

    private sealed class WordSlot(string answer, string clue)
    {
        public string Answer { get; } = answer;
        public string Clue { get; } = clue;
        public int Index { get; set; }
        public int Row { get; set; }
        public int Column { get; set; }
        public CrosswordDirection Direction { get; set; }
        public bool Placed { get; set; }

        public WordSlot Clone() =>
            new(Answer, Clue)
            {
                Index = Index,
                Row = Row,
                Column = Column,
                Direction = Direction,
                Placed = Placed
            };

        public void Restore(in SlotPlacement placement)
        {
            Row = placement.Row;
            Column = placement.Column;
            Direction = placement.Direction;
            Placed = placement.Placed;
        }
    }

    private readonly record struct SlotPlacement(
        int Row,
        int Column,
        CrosswordDirection Direction,
        bool Placed);

    private readonly record struct Candidate(
        int SlotIndex,
        int Row,
        int Column,
        CrosswordDirection Direction,
        int Crossings,
        int Area,
        int Squareness);

    private sealed class LayoutPoolItem
    {
        public required List<WordSlot> Slots { get; set; }
        public required GridState Grid { get; init; }
        public LayoutStats Stats { get; set; }
        public required string Signature { get; set; }
    }

    private readonly record struct LayoutStats(int Placed, int Crossings, int Area, int Squareness)
    {
        public bool IsBetterThan(in LayoutStats other)
        {
            if (Placed != other.Placed)
            {
                return Placed > other.Placed;
            }

            if (Crossings != other.Crossings)
            {
                return Crossings > other.Crossings;
            }

            if (Area != other.Area)
            {
                return Area < other.Area;
            }

            return Squareness < other.Squareness;
        }

        public bool IsBetterIgnoringSquareness(in LayoutStats other)
        {
            if (Placed != other.Placed)
            {
                return Placed > other.Placed;
            }

            if (Crossings != other.Crossings)
            {
                return Crossings > other.Crossings;
            }

            return Area < other.Area;
        }
    }

    public static CrosswordGenerationResult Generate(IReadOnlyList<CrosswordEntry> entries, Random random)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(random);

        if (entries.Count == 0)
        {
            return new CrosswordGenerationResult(CrosswordLayout.FromPlacements(0, 0, []), []);
        }

        var canonical = CreateCanonicalSlots(entries);
        var letters = LetterTable.FromSlots(canonical);
        var overlapScores = LetterOverlapScores(canonical);
        var workspace = new SearchWorkspace(entries.Count, letters);
        var pool = new List<LayoutPoolItem>(TopLayoutPoolSize);
        var grid = new GridState(letters);
        for (var attempt = 0; attempt < CrosswordLimits.GenerationAttempts; attempt++)
        {
            var slots = CreateSlots(canonical, random, attempt, overlapScores);
            grid.Clear();
            PlaceFirst(slots[0], grid);
            RunConstructive(slots, grid, random, attempt, workspace);
            RecenterIfNeeded(slots, grid);
            ConsiderForPool(pool, slots, grid);
        }

        var best = RefinePool(pool, random, workspace);
        return BuildLayout(best.Slots, best.Grid, entries);
    }

    private static List<WordSlot> CreateCanonicalSlots(IReadOnlyList<CrosswordEntry> entries) =>
        entries
            .Select(entry => new WordSlot(
                CrosswordText.NormalizeAnswer(entry.Answer ?? string.Empty),
                entry.Clue))
            .OrderByDescending(slot => slot.Answer.Length)
            .ThenBy(slot => slot.Answer, StringComparer.Ordinal)
            .ToList();

    private static List<WordSlot> CreateSlots(
        List<WordSlot> canonical,
        Random random,
        int attempt,
        int[] overlapScores)
    {
        var slots = canonical.Select(slot => new WordSlot(slot.Answer, slot.Clue)).ToList();
        if (attempt > 0 && slots.Count > 1)
        {
            var seedIndex = WeightedSeedIndex(overlapScores, random);
            if (seedIndex != 0)
            {
                (slots[0], slots[seedIndex]) = (slots[seedIndex], slots[0]);
            }
        }

        for (var index = 0; index < slots.Count; index++)
        {
            slots[index].Index = index;
        }

        return slots;
    }

    private static int WeightedSeedIndex(int[] scores, Random random)
    {
        var total = 0;
        for (var index = 0; index < scores.Length; index++)
        {
            total += scores[index];
        }

        var dart = random.Next(total);
        var cumulative = 0;
        for (var index = 0; index < scores.Length; index++)
        {
            cumulative += scores[index];
            if (dart < cumulative)
            {
                return index;
            }
        }

        return 0;
    }

    private static int[] LetterOverlapScores(List<WordSlot> slots)
    {
        var letterWords = new Dictionary<char, int>();
        foreach (var slot in slots)
        {
            foreach (var ch in slot.Answer.Where(CrosswordText.IsEditableAnswerChar).Distinct())
            {
                letterWords[ch] = letterWords.GetValueOrDefault(ch) + 1;
            }
        }

        var scores = new int[slots.Count];
        for (var index = 0; index < slots.Count; index++)
        {
            var score = slots[index].Answer.Length;
            foreach (var ch in slots[index].Answer.Where(CrosswordText.IsEditableAnswerChar).Distinct())
            {
                score += letterWords[ch] - 1;
            }

            scores[index] = Math.Max(1, score);
        }

        return scores;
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

        if (grid.OccupiedCount == 0)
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
            placements.Select(placement => placement.Answer),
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

    private static int CollectRemainingSlotIndices(List<WordSlot> slots, int[] order)
    {
        var remaining = 0;
        for (var index = 0; index < slots.Count; index++)
        {
            if (!slots[index].Placed)
            {
                order[remaining++] = index;
            }
        }

        return remaining;
    }

    private static Candidate ChooseShuffledCandidate(
        List<Candidate> moves,
        List<Candidate> subset,
        int firstSingleSlot,
        Random random)
    {
        if (MaxCrossings(moves) >= 2)
        {
            return PickBestTiedRandom(moves, random);
        }

        subset.Clear();
        for (var index = 0; index < moves.Count; index++)
        {
            if (moves[index].SlotIndex == firstSingleSlot)
            {
                subset.Add(moves[index]);
            }
        }

        return PickTopKCompact(subset, random);
    }

    private static bool TryCountCrossings(
        string word,
        CellPlacement placement,
        GridState grid,
        out int crossings)
    {
        crossings = 0;
        var (row, column, direction) = placement;
        for (var index = 0; index < word.Length; index++)
        {
            var (r, c) = CellAt(row, column, direction, index);
            if (!grid.TryGet(r, c, out var existing))
            {
                var perpA = Perpendicular(r, c, direction, -1);
                var perpB = Perpendicular(r, c, direction, +1);
                if (grid.TryGet(perpA.Row, perpA.Column, out _)
                    || grid.TryGet(perpB.Row, perpB.Column, out _))
                {
                    return false;
                }

                continue;
            }

            if (existing != word[index]
                || CrosswordText.IsFixedSeparator(existing)
                || grid.WordAt(r, c, direction) >= 0)
            {
                return false;
            }

            if (index > 0 && HasOccupiedCell(grid, CellAt(row, column, direction, index - 1)))
            {
                return false;
            }

            crossings++;
        }

        return true;
    }

    private static bool HasOccupiedCell(GridState grid, (int Row, int Column) cell) =>
        grid.TryGet(cell.Row, cell.Column, out _);
}
