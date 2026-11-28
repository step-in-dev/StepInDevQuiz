using System.Text;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public static class CrosswordGenerator
{
    private const int TopLayoutPoolSize = 3;
    private const int SingleCrossingTopK = 4;
    private const int LnsIterations = 16;
    private const int LnsIdleStop = 6;
    private const int HillClimbMaxPasses = 6;
    private const int RipUpFirstWordCandidates = 3;
    private const int RecenterMargin = CrosswordLimits.MaxWordLength;
    private const int MostConstrainedChance = 4;
    private const int SeedRow = CrosswordLimits.MaxGridSize;
    private const int SeedColumn = CrosswordLimits.MaxGridSize;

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
        public required List<WordSlot> Slots { get; init; }
        public required GridState Grid { get; init; }
        public int Placed { get; set; }
        public int Crossings { get; set; }
        public int Area { get; set; }
        public int Squareness { get; set; }
        public required string Signature { get; set; }
    }

    private sealed class SearchWorkspace(int wordCount)
    {
        public GridState Original { get; } = new();
        public GridState PostRemove { get; } = new();
        public GridState SavedA { get; } = new();
        public GridState Scratch { get; } = new();
        public GridState ReinsertBest { get; } = new();
        public SlotPlacement[] OriginalSlots { get; } = new SlotPlacement[wordCount];
        public SlotPlacement[] PostRemoveSlots { get; } = new SlotPlacement[wordCount];
        public SlotPlacement[] SavedASlots { get; } = new SlotPlacement[wordCount];
        public SlotPlacement[] ScratchSlots { get; } = new SlotPlacement[wordCount];
        public SlotPlacement[] ReinsertBestSlots { get; } = new SlotPlacement[wordCount];
        public List<Candidate> Moves { get; } = new(32);
        public Candidate[] TopMoves { get; } = new Candidate[RipUpFirstWordCandidates];
    }

    private sealed class GridState
    {
        public const int Stride = CrosswordLimits.MaxGridSize * 3;
        private const int CellCount = Stride * Stride;

        private readonly char[] _cells = new char[CellCount];
        private readonly short[] _acrossWordAt = new short[CellCount];
        private readonly short[] _downWordAt = new short[CellCount];
        private readonly int[] _occupiedRows = new int[CrosswordLimits.MaxGridSize * CrosswordLimits.MaxGridSize];
        private readonly int[] _occupiedCols = new int[CrosswordLimits.MaxGridSize * CrosswordLimits.MaxGridSize];
        private int _minRow;
        private int _maxRow;
        private int _minCol;
        private int _maxCol;
        private int _occupiedCount;
        private int _crossings;
        private bool _empty = true;

        public GridState()
        {
            Array.Fill(_acrossWordAt, (short)-1);
            Array.Fill(_downWordAt, (short)-1);
        }

        public int OccupiedCount => _occupiedCount;

        public int Crossings => _crossings;

        public GridState Clone()
        {
            var clone = new GridState();
            clone.CopyFrom(this);
            return clone;
        }

        public void CopyFrom(GridState other)
        {
            Array.Copy(other._cells, _cells, CellCount);
            Array.Copy(other._acrossWordAt, _acrossWordAt, CellCount);
            Array.Copy(other._downWordAt, _downWordAt, CellCount);
            _minRow = other._minRow;
            _maxRow = other._maxRow;
            _minCol = other._minCol;
            _maxCol = other._maxCol;
            _occupiedCount = other._occupiedCount;
            _crossings = other._crossings;
            _empty = other._empty;
            Array.Copy(other._occupiedRows, _occupiedRows, other._occupiedCount);
            Array.Copy(other._occupiedCols, _occupiedCols, other._occupiedCount);
        }

        public void Clear()
        {
            Array.Clear(_cells);
            Array.Fill(_acrossWordAt, (short)-1);
            Array.Fill(_downWordAt, (short)-1);
            _minRow = 0;
            _maxRow = 0;
            _minCol = 0;
            _maxCol = 0;
            _occupiedCount = 0;
            _crossings = 0;
            _empty = true;
        }

        public int OccupiedRowAt(int index) => _occupiedRows[index];

        public int OccupiedColumnAt(int index) => _occupiedCols[index];

        public bool TryGet(int row, int column, out char letter)
        {
            if ((uint)row >= Stride || (uint)column >= Stride)
            {
                letter = '\0';
                return false;
            }

            letter = _cells[IndexOf(row, column)];
            return letter != '\0';
        }

        public short WordAt(int row, int column, CrosswordDirection direction)
        {
            if ((uint)row >= Stride || (uint)column >= Stride)
            {
                return -1;
            }

            var index = IndexOf(row, column);
            return direction == CrosswordDirection.Across ? _acrossWordAt[index] : _downWordAt[index];
        }

        public short PerpendicularWordAt(int row, int column, CrosswordDirection along) =>
            WordAt(
                row,
                column,
                along == CrosswordDirection.Across ? CrosswordDirection.Down : CrosswordDirection.Across);

        public bool IsCrossing(int row, int column)
        {
            if ((uint)row >= Stride || (uint)column >= Stride)
            {
                return false;
            }

            var index = IndexOf(row, column);
            return _acrossWordAt[index] >= 0 && _downWordAt[index] >= 0;
        }

        public void GetBounds(out int minRow, out int maxRow, out int minCol, out int maxCol)
        {
            minRow = _minRow;
            maxRow = _maxRow;
            minCol = _minCol;
            maxCol = _maxCol;
        }

        public (int Rows, int Columns) Size()
        {
            if (_empty || _occupiedCount == 0)
            {
                return (0, 0);
            }

            return (_maxRow - _minRow + 1, _maxCol - _minCol + 1);
        }

        public bool WouldExceedMaxSize(int wordMinRow, int wordMaxRow, int wordMinCol, int wordMaxCol)
        {
            if (_empty)
            {
                return wordMaxRow - wordMinRow + 1 > CrosswordLimits.MaxGridSize
                    || wordMaxCol - wordMinCol + 1 > CrosswordLimits.MaxGridSize;
            }

            var minRow = Math.Min(_minRow, wordMinRow);
            var maxRow = Math.Max(_maxRow, wordMaxRow);
            if (maxRow - minRow + 1 > CrosswordLimits.MaxGridSize)
            {
                return true;
            }

            var minCol = Math.Min(_minCol, wordMinCol);
            var maxCol = Math.Max(_maxCol, wordMaxCol);
            return maxCol - minCol + 1 > CrosswordLimits.MaxGridSize;
        }

        public void Place(int slotIndex, string word, int row, int column, CrosswordDirection direction)
        {
            var id = (short)slotIndex;
            for (var index = 0; index < word.Length; index++)
            {
                var (r, c) = CellAt(row, column, direction, index);
                var cell = IndexOf(r, c);
                var wasEmpty = _cells[cell] == '\0';
                _cells[cell] = word[index];
                if (direction == CrosswordDirection.Across)
                {
                    _acrossWordAt[cell] = id;
                    if (_downWordAt[cell] >= 0)
                    {
                        _crossings++;
                    }
                }
                else
                {
                    _downWordAt[cell] = id;
                    if (_acrossWordAt[cell] >= 0)
                    {
                        _crossings++;
                    }
                }

                if (wasEmpty)
                {
                    _occupiedRows[_occupiedCount] = r;
                    _occupiedCols[_occupiedCount] = c;
                    _occupiedCount++;
                }

                ExpandBounds(r, c);
            }
        }

        public void Remove(string word, int row, int column, CrosswordDirection direction)
        {
            for (var index = 0; index < word.Length; index++)
            {
                var (r, c) = CellAt(row, column, direction, index);
                var cell = IndexOf(r, c);
                if (direction == CrosswordDirection.Across)
                {
                    if (_downWordAt[cell] >= 0)
                    {
                        _crossings--;
                    }

                    _acrossWordAt[cell] = -1;
                }
                else
                {
                    if (_acrossWordAt[cell] >= 0)
                    {
                        _crossings--;
                    }

                    _downWordAt[cell] = -1;
                }

                if (_acrossWordAt[cell] < 0 && _downWordAt[cell] < 0)
                {
                    _cells[cell] = '\0';
                    RemoveOccupied(r, c);
                }
            }
        }

        public void RecomputeBounds(List<WordSlot> slots)
        {
            _empty = true;
            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (!slot.Placed)
                {
                    continue;
                }

                for (var index = 0; index < slot.Answer.Length; index++)
                {
                    var (r, c) = CellAt(slot.Row, slot.Column, slot.Direction, index);
                    ExpandBounds(r, c);
                }
            }
        }

        private void RemoveOccupied(int row, int column)
        {
            for (var index = 0; index < _occupiedCount; index++)
            {
                if (_occupiedRows[index] != row || _occupiedCols[index] != column)
                {
                    continue;
                }

                _occupiedCount--;
                _occupiedRows[index] = _occupiedRows[_occupiedCount];
                _occupiedCols[index] = _occupiedCols[_occupiedCount];
                return;
            }
        }

        private void ExpandBounds(int row, int column)
        {
            if (_empty)
            {
                _minRow = row;
                _maxRow = row;
                _minCol = column;
                _maxCol = column;
                _empty = false;
                return;
            }

            if (row < _minRow)
            {
                _minRow = row;
            }

            if (row > _maxRow)
            {
                _maxRow = row;
            }

            if (column < _minCol)
            {
                _minCol = column;
            }

            if (column > _maxCol)
            {
                _maxCol = column;
            }
        }

        private static int IndexOf(int row, int column) => (row * Stride) + column;
    }

    public static CrosswordGenerationResult Generate(IReadOnlyList<CrosswordEntry> entries, Random random)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(random);

        if (entries.Count == 0)
        {
            return new CrosswordGenerationResult(CrosswordLayout.FromPlacements(0, 0, []), []);
        }

        var overlapScores = LetterOverlapScores(CreateCanonicalSlots(entries));
        var pool = new List<LayoutPoolItem>(TopLayoutPoolSize);
        var grid = new GridState();
        for (var attempt = 0; attempt < CrosswordLimits.GenerationAttempts; attempt++)
        {
            var slots = CreateSlots(entries, random, attempt, overlapScores);
            grid.Clear();
            PlaceFirst(slots[0], grid);
            RunConstructive(slots, grid, random, attempt);
            RecenterIfNeeded(slots, grid);
            ConsiderForPool(pool, slots, grid);
        }

        var best = RefinePool(pool, random);
        return BuildLayout(best.Slots, best.Grid, entries);
    }

    private static List<WordSlot> CreateCanonicalSlots(IReadOnlyList<CrosswordEntry> entries) =>
        entries
            .Select(entry => new WordSlot(entry.Answer, entry.Clue))
            .OrderByDescending(slot => slot.Answer.Length)
            .ThenBy(slot => slot.Answer, StringComparer.Ordinal)
            .ToList();

    private static List<WordSlot> CreateSlots(
        IReadOnlyList<CrosswordEntry> entries,
        Random random,
        int attempt,
        int[] overlapScores)
    {
        var slots = CreateCanonicalSlots(entries);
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
            foreach (var ch in slot.Answer.Distinct())
            {
                letterWords[ch] = letterWords.GetValueOrDefault(ch) + 1;
            }
        }

        var scores = new int[slots.Count];
        for (var index = 0; index < slots.Count; index++)
        {
            var score = slots[index].Answer.Length;
            foreach (var ch in slots[index].Answer.Distinct())
            {
                score += letterWords[ch] - 1;
            }

            scores[index] = Math.Max(1, score);
        }

        return scores;
    }

    private static void PlaceFirst(WordSlot slot, GridState grid) =>
        PlaceWord(slot, SeedRow, SeedColumn, CrosswordDirection.Across, grid);

    private static void PlaceWord(WordSlot slot, Candidate candidate, GridState grid) =>
        PlaceWord(slot, candidate.Row, candidate.Column, candidate.Direction, grid);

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
        grid.Place(slot.Index, slot.Answer, row, column, direction);
    }

    private static void RemoveWord(WordSlot slot, GridState grid, List<WordSlot> slots)
    {
        if (!slot.Placed)
        {
            return;
        }

        grid.Remove(slot.Answer, slot.Row, slot.Column, slot.Direction);
        slot.Placed = false;
        grid.RecomputeBounds(slots);
    }

    private static void RunConstructive(List<WordSlot> slots, GridState grid, Random random, int attempt)
    {
        if (attempt > 0 && attempt % 3 != 0)
        {
            RunShuffledConstructive(slots, grid, random);
            return;
        }

        var moves = new List<Candidate>(64);
        while (true)
        {
            moves.Clear();
            CollectUnplacedMoves(slots, grid, moves);
            if (moves.Count == 0)
            {
                return;
            }

            var chosen = PickConstructiveMove(moves, slots, random, attempt);
            PlaceWord(slots[chosen.SlotIndex], chosen, grid);
        }
    }

    private static void RunShuffledConstructive(List<WordSlot> slots, GridState grid, Random random)
    {
        var moves = new List<Candidate>(32);
        var order = new int[slots.Count];
        while (true)
        {
            var remaining = 0;
            for (var index = 0; index < slots.Count; index++)
            {
                if (!slots[index].Placed)
                {
                    order[remaining++] = index;
                }
            }

            if (remaining == 0)
            {
                return;
            }

            ShufflePrefix(order, remaining, random);
            moves.Clear();
            var firstSingleSlot = -1;
            for (var index = 0; index < remaining; index++)
            {
                var before = moves.Count;
                FindCandidates(slots[order[index]], grid, moves);
                if (moves.Count == before)
                {
                    continue;
                }

                if (firstSingleSlot < 0)
                {
                    firstSingleSlot = order[index];
                }
            }

            if (moves.Count == 0)
            {
                return;
            }

            Candidate chosen;
            if (MaxCrossings(moves) >= 2)
            {
                chosen = PickBestTiedRandom(moves, random);
            }
            else
            {
                var subset = new List<Candidate>(8);
                for (var index = 0; index < moves.Count; index++)
                {
                    if (moves[index].SlotIndex == firstSingleSlot)
                    {
                        subset.Add(moves[index]);
                    }
                }

                chosen = PickTopKCompact(subset, random);
            }

            PlaceWord(slots[chosen.SlotIndex], chosen, grid);
        }
    }

    private static void CollectUnplacedMoves(List<WordSlot> slots, GridState grid, List<Candidate> moves)
    {
        for (var index = 0; index < slots.Count; index++)
        {
            if (!slots[index].Placed)
            {
                FindCandidates(slots[index], grid, moves);
            }
        }
    }

    private static void FindCandidates(WordSlot slot, GridState grid, List<Candidate> candidates)
    {
        if (grid.OccupiedCount == 0)
        {
            return;
        }

        var word = slot.Answer;
        for (var cellIndex = 0; cellIndex < grid.OccupiedCount; cellIndex++)
        {
            var letterRow = grid.OccupiedRowAt(cellIndex);
            var letterCol = grid.OccupiedColumnAt(cellIndex);
            if (!grid.TryGet(letterRow, letterCol, out var letter))
            {
                continue;
            }

            var hasAcross = grid.WordAt(letterRow, letterCol, CrosswordDirection.Across) >= 0;
            var hasDown = grid.WordAt(letterRow, letterCol, CrosswordDirection.Down) >= 0;
            for (var wordIndex = 0; wordIndex < word.Length; wordIndex++)
            {
                if (word[wordIndex] != letter)
                {
                    continue;
                }

                if (!hasAcross)
                {
                    TryAddCandidate(
                        candidates,
                        slot,
                        grid,
                        letterRow,
                        letterCol - wordIndex,
                        CrosswordDirection.Across,
                        wordIndex);
                }

                if (!hasDown)
                {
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
        }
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
        for (var index = 0; index < candidates.Count; index++)
        {
            var existing = candidates[index];
            if (existing.SlotIndex == slot.Index
                && existing.Row == row
                && existing.Column == column
                && existing.Direction == direction)
            {
                return;
            }
        }

        if (!CanPlace(slot.Answer, row, column, direction, grid, out var crossings, out var area, out var squareness))
        {
            return;
        }

        if (crossings == 0)
        {
            return;
        }

        var (crossRow, crossCol) = CellAt(row, column, direction, forcedCrossingIndex);
        if (!grid.TryGet(crossRow, crossCol, out _))
        {
            return;
        }

        candidates.Add(new Candidate(slot.Index, row, column, direction, crossings, area, squareness));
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

        int wordMinRow;
        int wordMaxRow;
        int wordMinCol;
        int wordMaxCol;
        if (direction == CrosswordDirection.Across)
        {
            wordMinRow = row;
            wordMaxRow = row;
            wordMinCol = column;
            wordMaxCol = column + word.Length - 1;
        }
        else
        {
            wordMinRow = row;
            wordMaxRow = row + word.Length - 1;
            wordMinCol = column;
            wordMaxCol = column;
        }

        if ((uint)wordMinRow >= GridState.Stride
            || (uint)wordMaxRow >= GridState.Stride
            || (uint)wordMinCol >= GridState.Stride
            || (uint)wordMaxCol >= GridState.Stride)
        {
            return false;
        }

        if (grid.WouldExceedMaxSize(wordMinRow, wordMaxRow, wordMinCol, wordMaxCol))
        {
            return false;
        }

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

        for (var index = 0; index < word.Length; index++)
        {
            var (r, c) = CellAt(row, column, direction, index);
            if (grid.TryGet(r, c, out var existing))
            {
                if (existing != word[index] || grid.WordAt(r, c, direction) >= 0)
                {
                    return false;
                }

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
                var perpA = Perpendicular(r, c, direction, -1);
                var perpB = Perpendicular(r, c, direction, +1);
                if (grid.TryGet(perpA.Row, perpA.Column, out _)
                    || grid.TryGet(perpB.Row, perpB.Column, out _))
                {
                    return false;
                }
            }
        }

        grid.GetBounds(out var minRow, out var maxRow, out var minCol, out var maxCol);
        if (grid.OccupiedCount > 0)
        {
            minRow = Math.Min(minRow, wordMinRow);
            maxRow = Math.Max(maxRow, wordMaxRow);
            minCol = Math.Min(minCol, wordMinCol);
            maxCol = Math.Max(maxCol, wordMaxCol);
        }
        else
        {
            minRow = wordMinRow;
            maxRow = wordMaxRow;
            minCol = wordMinCol;
            maxCol = wordMaxCol;
        }

        var rows = maxRow - minRow + 1;
        var columns = maxCol - minCol + 1;
        area = rows * columns;
        squareness = Math.Abs(rows - columns);
        return true;
    }

    private static Candidate PickConstructiveMove(
        List<Candidate> moves,
        List<WordSlot> slots,
        Random random,
        int attempt)
    {
        if (attempt == 0)
        {
            return PickDeterministic(moves, slots);
        }

        if (MaxCrossings(moves) >= 2)
        {
            return PickBestTiedRandom(moves, random);
        }

        if (random.Next(MostConstrainedChance) == 0)
        {
            return PickMostConstrained(moves, slots, random);
        }

        return PickTopKCompact(moves, random);
    }

    private static Candidate PickDeterministic(List<Candidate> moves, List<WordSlot> slots)
    {
        var best = moves[0];
        for (var index = 1; index < moves.Count; index++)
        {
            if (CompareDeterministic(moves[index], best, slots) < 0)
            {
                best = moves[index];
            }
        }

        return best;
    }

    private static int CompareDeterministic(Candidate left, Candidate right, List<WordSlot> slots)
    {
        var comparison = right.Crossings.CompareTo(left.Crossings);
        if (comparison != 0)
        {
            return comparison;
        }

        comparison = left.Area.CompareTo(right.Area);
        if (comparison != 0)
        {
            return comparison;
        }

        comparison = left.Squareness.CompareTo(right.Squareness);
        if (comparison != 0)
        {
            return comparison;
        }

        comparison = slots[right.SlotIndex].Answer.Length.CompareTo(slots[left.SlotIndex].Answer.Length);
        if (comparison != 0)
        {
            return comparison;
        }

        comparison = string.CompareOrdinal(slots[left.SlotIndex].Answer, slots[right.SlotIndex].Answer);
        if (comparison != 0)
        {
            return comparison;
        }

        comparison = left.Direction.CompareTo(right.Direction);
        if (comparison != 0)
        {
            return comparison;
        }

        comparison = left.Row.CompareTo(right.Row);
        return comparison != 0 ? comparison : left.Column.CompareTo(right.Column);
    }

    private static Candidate PickBestTiedRandom(List<Candidate> moves, Random random)
    {
        var best = moves[0];
        for (var index = 1; index < moves.Count; index++)
        {
            if (CompareGreedy(moves[index], best) < 0)
            {
                best = moves[index];
            }
        }

        var tied = 0;
        for (var index = 0; index < moves.Count; index++)
        {
            if (IsGreedyTie(moves[index], best))
            {
                tied++;
            }
        }

        var pick = random.Next(tied);
        for (var index = 0; index < moves.Count; index++)
        {
            if (!IsGreedyTie(moves[index], best))
            {
                continue;
            }

            if (pick == 0)
            {
                return moves[index];
            }

            pick--;
        }

        return best;
    }

    private static int CompareGreedy(Candidate left, Candidate right)
    {
        var comparison = right.Crossings.CompareTo(left.Crossings);
        if (comparison != 0)
        {
            return comparison;
        }

        comparison = left.Area.CompareTo(right.Area);
        return comparison != 0 ? comparison : left.Squareness.CompareTo(right.Squareness);
    }

    private static bool IsGreedyTie(Candidate left, Candidate right) =>
        left.Crossings == right.Crossings
        && left.Area == right.Area
        && left.Squareness == right.Squareness;

    private static Candidate PickMostConstrained(
        List<Candidate> moves,
        List<WordSlot> slots,
        Random random)
    {
        var counts = new int[slots.Count];
        for (var index = 0; index < moves.Count; index++)
        {
            counts[moves[index].SlotIndex]++;
        }

        var minCount = int.MaxValue;
        for (var index = 0; index < counts.Length; index++)
        {
            if (counts[index] > 0 && counts[index] < minCount)
            {
                minCount = counts[index];
            }
        }

        var tiedSlots = 0;
        for (var index = 0; index < counts.Length; index++)
        {
            if (counts[index] == minCount)
            {
                tiedSlots++;
            }
        }

        var pick = random.Next(tiedSlots);
        var chosenSlot = 0;
        for (var index = 0; index < counts.Length; index++)
        {
            if (counts[index] != minCount)
            {
                continue;
            }

            if (pick == 0)
            {
                chosenSlot = index;
                break;
            }

            pick--;
        }

        var subset = new List<Candidate>(minCount);
        for (var index = 0; index < moves.Count; index++)
        {
            if (moves[index].SlotIndex == chosenSlot)
            {
                subset.Add(moves[index]);
            }
        }

        return PickTopKCompact(subset, random);
    }

    private static Candidate PickTopKCompact(List<Candidate> moves, Random random)
    {
        moves.Sort(static (left, right) =>
        {
            var comparison = left.Area.CompareTo(right.Area);
            return comparison != 0 ? comparison : left.Squareness.CompareTo(right.Squareness);
        });

        var top = Math.Min(SingleCrossingTopK, moves.Count);
        return moves[random.Next(top)];
    }

    private static int MaxCrossings(List<Candidate> moves)
    {
        var max = 0;
        for (var index = 0; index < moves.Count; index++)
        {
            if (moves[index].Crossings > max)
            {
                max = moves[index].Crossings;
            }
        }

        return max;
    }

    private static void ConsiderForPool(List<LayoutPoolItem> pool, List<WordSlot> slots, GridState grid)
    {
        var stats = ReadStats(slots, grid);
        var worstIndex = 0;
        if (pool.Count == TopLayoutPoolSize)
        {
            for (var index = 1; index < pool.Count; index++)
            {
                if (IsBetter(pool[worstIndex], pool[index]))
                {
                    worstIndex = index;
                }
            }

            if (!IsBetter(stats.Placed, stats.Crossings, stats.Area, stats.Squareness, pool[worstIndex]))
            {
                return;
            }
        }

        var signature = PlacementSignature(slots, grid);
        for (var index = 0; index < pool.Count; index++)
        {
            if (pool[index].Signature != signature)
            {
                continue;
            }

            if (IsBetter(stats.Placed, stats.Crossings, stats.Area, stats.Squareness, pool[index]))
            {
                pool[index] = CreatePoolItem(slots, grid, stats, signature);
            }

            return;
        }

        if (pool.Count < TopLayoutPoolSize)
        {
            pool.Add(CreatePoolItem(slots, grid, stats, signature));
            return;
        }

        pool[worstIndex] = CreatePoolItem(slots, grid, stats, signature);
    }

    private static LayoutPoolItem CreatePoolItem(
        List<WordSlot> slots,
        GridState grid,
        in LayoutStats stats,
        string signature) =>
        new()
        {
            Slots = CloneSlots(slots),
            Grid = grid.Clone(),
            Placed = stats.Placed,
            Crossings = stats.Crossings,
            Area = stats.Area,
            Squareness = stats.Squareness,
            Signature = signature
        };

    private readonly record struct LayoutStats(int Placed, int Crossings, int Area, int Squareness);

    private static LayoutStats ReadStats(List<WordSlot> slots, GridState grid)
    {
        var (rows, columns) = grid.Size();
        return new LayoutStats(CountPlaced(slots), grid.Crossings, rows * columns, Math.Abs(rows - columns));
    }

    private static void RefreshStats(LayoutPoolItem item)
    {
        var stats = ReadStats(item.Slots, item.Grid);
        item.Placed = stats.Placed;
        item.Crossings = stats.Crossings;
        item.Area = stats.Area;
        item.Squareness = stats.Squareness;
        item.Signature = PlacementSignature(item.Slots, item.Grid);
    }

    private static string PlacementSignature(List<WordSlot> slots, GridState grid)
    {
        if (grid.OccupiedCount == 0)
        {
            return string.Empty;
        }

        grid.GetBounds(out var minRow, out _, out var minCol, out _);
        var parts = new List<string>(slots.Count);
        for (var index = 0; index < slots.Count; index++)
        {
            var slot = slots[index];
            if (!slot.Placed)
            {
                continue;
            }

            parts.Add($"{slot.Answer}:{slot.Row - minRow}:{slot.Column - minCol}:{(int)slot.Direction}");
        }

        parts.Sort(StringComparer.Ordinal);
        var builder = new StringBuilder();
        for (var index = 0; index < parts.Count; index++)
        {
            if (index > 0)
            {
                builder.Append('|');
            }

            builder.Append(parts[index]);
        }

        return builder.ToString();
    }

    private static List<WordSlot> CloneSlots(List<WordSlot> slots)
    {
        var clone = new List<WordSlot>(slots.Count);
        for (var index = 0; index < slots.Count; index++)
        {
            clone.Add(slots[index].Clone());
        }

        return clone;
    }

    private static LayoutPoolItem RefinePool(List<LayoutPoolItem> pool, Random random)
    {
        var bestIndex = 0;
        for (var index = 1; index < pool.Count; index++)
        {
            if (IsBetter(pool[index], pool[bestIndex]))
            {
                bestIndex = index;
            }
        }

        var secondIndex = -1;
        for (var index = 0; index < pool.Count; index++)
        {
            if (index == bestIndex)
            {
                continue;
            }

            if (secondIndex < 0 || IsBetter(pool[index], pool[secondIndex]))
            {
                secondIndex = index;
            }
        }

        RefineLayout(pool[bestIndex], random);
        if (secondIndex >= 0)
        {
            RefineLayout(pool[secondIndex], random);
        }

        if (secondIndex >= 0 && IsBetter(pool[secondIndex], pool[bestIndex]))
        {
            return pool[secondIndex];
        }

        return pool[bestIndex];
    }

    private static void RefineLayout(LayoutPoolItem item, Random random)
    {
        RunLocalSearch(item.Slots, item.Grid, random);
        RecenterIfNeeded(item.Slots, item.Grid);
        RefreshStats(item);
    }

    private static void RunLocalSearch(List<WordSlot> slots, GridState grid, Random random)
    {
        var workspace = new SearchWorkspace(slots.Count);
        RelocateHillClimb(slots, grid, random, workspace);
        var idle = 0;
        for (var iteration = 0; iteration < LnsIterations; iteration++)
        {
            RecenterIfNeeded(slots, grid);
            if (!TryRipUpPair(slots, grid, random, workspace))
            {
                idle++;
                if (idle >= LnsIdleStop)
                {
                    break;
                }

                continue;
            }

            idle = 0;
            RelocateHillClimb(slots, grid, random, workspace);
        }

        TryPlaceUnplaced(slots, grid, random);
    }

    private static void RelocateHillClimb(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace)
    {
        var order = new int[slots.Count];
        var passes = 0;
        bool improved;
        do
        {
            improved = false;
            passes++;
            RecenterIfNeeded(slots, grid);
            var placedCount = FillPlacedOrder(slots, grid, order, random);
            for (var index = 0; index < placedCount; index++)
            {
                var slot = slots[order[index]];
                if (!slot.Placed || !CanSafelyRemove(slots, grid, slot.Index, skipB: -1))
                {
                    continue;
                }

                if (TryRelocateWord(slots, grid, random, workspace, slot, placedCount == slots.Count))
                {
                    improved = true;
                }
            }
        }
        while (improved && passes < HillClimbMaxPasses);

        TryPlaceUnplaced(slots, grid, random);
    }

    private static bool TryRelocateWord(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace,
        WordSlot slot,
        bool allPlaced)
    {
        var before = ReadStats(slots, grid);
        var oldRow = slot.Row;
        var oldColumn = slot.Column;
        var oldDirection = slot.Direction;
        if (!allPlaced)
        {
            workspace.Scratch.CopyFrom(grid);
            CapturePlacements(slots, workspace.ScratchSlots);
        }

        RemoveWord(slot, grid, slots);
        workspace.Moves.Clear();
        FindCandidates(slot, grid, workspace.Moves);
        if (workspace.Moves.Count == 0)
        {
            PlaceWord(slot, oldRow, oldColumn, oldDirection, grid);
            return false;
        }

        PlaceWord(slot, PickBestTiedRandom(workspace.Moves, random), grid);
        if (!allPlaced)
        {
            TryPlaceUnplaced(slots, grid, random);
        }

        if (IsBetterCore(ReadStats(slots, grid), before))
        {
            return true;
        }

        if (allPlaced)
        {
            RemoveWord(slot, grid, slots);
            PlaceWord(slot, oldRow, oldColumn, oldDirection, grid);
            return false;
        }

        grid.CopyFrom(workspace.Scratch);
        RestorePlacements(slots, workspace.ScratchSlots);
        return false;
    }

    private static bool TryRipUpPair(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace)
    {
        var first = PickLowCrossingWord(slots, grid, random, exceptIndex: -1);
        if (first < 0)
        {
            return false;
        }

        var second = PickSecondWord(slots, grid, random, first);
        if (second < 0 || second == first || !CanSafelyRemove(slots, grid, first, second))
        {
            return false;
        }

        var original = ReadStats(slots, grid);
        workspace.Original.CopyFrom(grid);
        CapturePlacements(slots, workspace.OriginalSlots);
        RemoveWord(slots[first], grid, slots);
        RemoveWord(slots[second], grid, slots);
        workspace.PostRemove.CopyFrom(grid);
        CapturePlacements(slots, workspace.PostRemoveSlots);

        var statsA = ReinsertPair(slots, grid, random, workspace, indexA: first, indexB: second);
        workspace.SavedA.CopyFrom(grid);
        CapturePlacements(slots, workspace.SavedASlots);

        grid.CopyFrom(workspace.PostRemove);
        RestorePlacements(slots, workspace.PostRemoveSlots);
        var statsB = ReinsertPair(slots, grid, random, workspace, indexA: second, indexB: first);

        var preferA = IsBetter(statsA, statsB);
        var chosen = preferA ? statsA : statsB;
        if (!IsBetterCore(chosen, original))
        {
            grid.CopyFrom(workspace.Original);
            RestorePlacements(slots, workspace.OriginalSlots);
            return false;
        }

        if (preferA)
        {
            grid.CopyFrom(workspace.SavedA);
            RestorePlacements(slots, workspace.SavedASlots);
        }

        return true;
    }

    private static LayoutStats ReinsertPair(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace,
        int indexA,
        int indexB)
    {
        workspace.Scratch.CopyFrom(grid);
        CapturePlacements(slots, workspace.ScratchSlots);

        workspace.Moves.Clear();
        if (grid.OccupiedCount > 0)
        {
            FindCandidates(slots[indexA], grid, workspace.Moves);
        }

        if (workspace.Moves.Count == 0)
        {
            TryPlaceSlot(slots[indexA], grid, random, workspace.Moves);
            TryPlaceSlot(slots[indexB], grid, random, workspace.Moves);
            TryPlaceUnplaced(slots, grid, random);
            return ReadStats(slots, grid);
        }

        var topCount = CollectTopGreedy(workspace.Moves, workspace.TopMoves, RipUpFirstWordCandidates);
        var haveBest = false;
        var bestStats = default(LayoutStats);
        for (var index = 0; index < topCount; index++)
        {
            grid.CopyFrom(workspace.Scratch);
            RestorePlacements(slots, workspace.ScratchSlots);
            PlaceWord(slots[indexA], workspace.TopMoves[index], grid);
            TryPlaceSlot(slots[indexB], grid, random, workspace.Moves);
            TryPlaceUnplaced(slots, grid, random);
            var stats = ReadStats(slots, grid);
            if (haveBest && !IsBetter(stats, bestStats))
            {
                continue;
            }

            haveBest = true;
            bestStats = stats;
            workspace.ReinsertBest.CopyFrom(grid);
            CapturePlacements(slots, workspace.ReinsertBestSlots);
        }

        grid.CopyFrom(workspace.ReinsertBest);
        RestorePlacements(slots, workspace.ReinsertBestSlots);
        return bestStats;
    }

    private static int CollectTopGreedy(List<Candidate> moves, Candidate[] dest, int max)
    {
        moves.Sort(CompareGreedy);
        var count = 0;
        for (var index = 0; index < moves.Count && count < max; index++)
        {
            var candidate = moves[index];
            var duplicate = false;
            for (var existing = 0; existing < count; existing++)
            {
                if (dest[existing].SlotIndex == candidate.SlotIndex
                    && dest[existing].Row == candidate.Row
                    && dest[existing].Column == candidate.Column
                    && dest[existing].Direction == candidate.Direction)
                {
                    duplicate = true;
                    break;
                }
            }

            if (duplicate)
            {
                continue;
            }

            dest[count++] = candidate;
        }

        return count;
    }

    private static void TryPlaceSlot(WordSlot slot, GridState grid, Random random, List<Candidate> moves)
    {
        if (slot.Placed)
        {
            return;
        }

        if (grid.OccupiedCount == 0)
        {
            PlaceFirst(slot, grid);
            return;
        }

        moves.Clear();
        FindCandidates(slot, grid, moves);
        if (moves.Count == 0)
        {
            return;
        }

        PlaceWord(slot, PickBestTiedRandom(moves, random), grid);
    }

    private static void TryPlaceUnplaced(List<WordSlot> slots, GridState grid, Random random)
    {
        var moves = new List<Candidate>(32);
        while (true)
        {
            moves.Clear();
            CollectUnplacedMoves(slots, grid, moves);
            if (moves.Count == 0)
            {
                return;
            }

            var chosen = PickBestTiedRandom(moves, random);
            PlaceWord(slots[chosen.SlotIndex], chosen, grid);
        }
    }

    private static int FillPlacedOrder(List<WordSlot> slots, GridState grid, int[] order, Random random)
    {
        var count = 0;
        for (var index = 0; index < slots.Count; index++)
        {
            if (slots[index].Placed)
            {
                order[count++] = index;
            }
        }

        ShufflePrefix(order, count, random);
        Span<int> crossings = stackalloc int[count];
        for (var index = 0; index < count; index++)
        {
            crossings[index] = CountWordCrossings(slots[order[index]], grid);
        }

        for (var index = 1; index < count; index++)
        {
            var slotIndex = order[index];
            var crossing = crossings[index];
            var insert = index;
            while (insert > 0 && crossings[insert - 1] > crossing)
            {
                order[insert] = order[insert - 1];
                crossings[insert] = crossings[insert - 1];
                insert--;
            }

            order[insert] = slotIndex;
            crossings[insert] = crossing;
        }

        return count;
    }

    private static int PickLowCrossingWord(List<WordSlot> slots, GridState grid, Random random, int exceptIndex)
    {
        var total = 0;
        for (var index = 0; index < slots.Count; index++)
        {
            if (slots[index].Placed && index != exceptIndex)
            {
                total += LowCrossingWeight(CountWordCrossings(slots[index], grid));
            }
        }

        if (total == 0)
        {
            return -1;
        }

        var dart = random.Next(total);
        var cumulative = 0;
        for (var index = 0; index < slots.Count; index++)
        {
            if (!slots[index].Placed || index == exceptIndex)
            {
                continue;
            }

            cumulative += LowCrossingWeight(CountWordCrossings(slots[index], grid));
            if (dart < cumulative)
            {
                return index;
            }
        }

        return -1;
    }

    private static int PickSecondWord(List<WordSlot> slots, GridState grid, Random random, int first)
    {
        if (random.Next(2) == 0)
        {
            var neighbor = PickNeighbor(slots[first], grid, random);
            if (neighbor >= 0)
            {
                return neighbor;
            }
        }

        return PickLowCrossingWord(slots, grid, random, first);
    }

    private static int PickNeighbor(WordSlot slot, GridState grid, Random random)
    {
        var neighbors = new int[slot.Answer.Length];
        var count = 0;
        for (var index = 0; index < slot.Answer.Length; index++)
        {
            var (row, column) = CellAt(slot.Row, slot.Column, slot.Direction, index);
            var other = grid.PerpendicularWordAt(row, column, slot.Direction);
            if (other < 0)
            {
                continue;
            }

            var seen = false;
            for (var existing = 0; existing < count; existing++)
            {
                if (neighbors[existing] == other)
                {
                    seen = true;
                    break;
                }
            }

            if (!seen)
            {
                neighbors[count++] = other;
            }
        }

        return count == 0 ? -1 : neighbors[random.Next(count)];
    }

    private static int LowCrossingWeight(int crossings) => 1 + Math.Max(0, 3 - crossings);

    private static int CountWordCrossings(WordSlot slot, GridState grid)
    {
        var crossings = 0;
        for (var index = 0; index < slot.Answer.Length; index++)
        {
            var (row, column) = CellAt(slot.Row, slot.Column, slot.Direction, index);
            if (grid.IsCrossing(row, column))
            {
                crossings++;
            }
        }

        return crossings;
    }

    private static bool CanSafelyRemove(List<WordSlot> slots, GridState grid, int skipA, int skipB)
    {
        if (WouldLeaveOrphanAdjacency(slots[skipA], grid, skipA, skipB))
        {
            return false;
        }

        if (skipB >= 0 && WouldLeaveOrphanAdjacency(slots[skipB], grid, skipA, skipB))
        {
            return false;
        }

        return RemainingWordsConnected(slots, grid, skipA, skipB);
    }

    private static bool WouldLeaveOrphanAdjacency(WordSlot slot, GridState grid, int skipA, int skipB)
    {
        for (var index = 0; index < slot.Answer.Length - 1; index++)
        {
            var first = CellAt(slot.Row, slot.Column, slot.Direction, index);
            var second = CellAt(slot.Row, slot.Column, slot.Direction, index + 1);
            if (CellOccupiedByRemaining(grid, first.Row, first.Column, skipA, skipB)
                && CellOccupiedByRemaining(grid, second.Row, second.Column, skipA, skipB))
            {
                return true;
            }
        }

        return false;
    }

    private static bool CellOccupiedByRemaining(GridState grid, int row, int column, int skipA, int skipB)
    {
        var across = grid.WordAt(row, column, CrosswordDirection.Across);
        if (across >= 0 && across != skipA && across != skipB)
        {
            return true;
        }

        var down = grid.WordAt(row, column, CrosswordDirection.Down);
        return down >= 0 && down != skipA && down != skipB;
    }

    private static bool RemainingWordsConnected(List<WordSlot> slots, GridState grid, int skipA, int skipB)
    {
        var remaining = 0;
        var start = -1;
        for (var index = 0; index < slots.Count; index++)
        {
            if (!slots[index].Placed || index == skipA || index == skipB)
            {
                continue;
            }

            remaining++;
            if (start < 0)
            {
                start = index;
            }
        }

        if (remaining <= 1)
        {
            return true;
        }

        Span<bool> visited = stackalloc bool[slots.Count];
        Span<int> queue = stackalloc int[slots.Count];
        var head = 0;
        var tail = 0;
        visited[start] = true;
        queue[tail++] = start;
        var seen = 0;
        while (head < tail)
        {
            var index = queue[head++];
            seen++;
            EnqueueNeighbors(slots[index], grid, skipA, skipB, visited, queue, ref tail);
        }

        return seen == remaining;
    }

    private static void EnqueueNeighbors(
        WordSlot slot,
        GridState grid,
        int skipA,
        int skipB,
        Span<bool> visited,
        Span<int> queue,
        ref int tail)
    {
        for (var index = 0; index < slot.Answer.Length; index++)
        {
            var (row, column) = CellAt(slot.Row, slot.Column, slot.Direction, index);
            var other = grid.PerpendicularWordAt(row, column, slot.Direction);
            if (other < 0 || other == skipA || other == skipB || visited[other])
            {
                continue;
            }

            visited[other] = true;
            queue[tail++] = other;
        }
    }

    private static void RecenterIfNeeded(List<WordSlot> slots, GridState grid)
    {
        if (grid.OccupiedCount == 0)
        {
            return;
        }

        grid.GetBounds(out var minRow, out var maxRow, out var minCol, out var maxCol);
        if (minRow >= RecenterMargin
            && maxRow < GridState.Stride - RecenterMargin
            && minCol >= RecenterMargin
            && maxCol < GridState.Stride - RecenterMargin)
        {
            return;
        }

        var rows = maxRow - minRow + 1;
        var columns = maxCol - minCol + 1;
        var deltaRow = ((GridState.Stride - rows) / 2) - minRow;
        var deltaCol = ((GridState.Stride - columns) / 2) - minCol;
        if (deltaRow == 0 && deltaCol == 0)
        {
            return;
        }

        grid.Clear();
        for (var index = 0; index < slots.Count; index++)
        {
            var slot = slots[index];
            if (!slot.Placed)
            {
                continue;
            }

            slot.Row += deltaRow;
            slot.Column += deltaCol;
            grid.Place(slot.Index, slot.Answer, slot.Row, slot.Column, slot.Direction);
        }
    }

    private static void CapturePlacements(List<WordSlot> slots, SlotPlacement[] dest)
    {
        for (var index = 0; index < slots.Count; index++)
        {
            var slot = slots[index];
            dest[index] = new SlotPlacement(slot.Row, slot.Column, slot.Direction, slot.Placed);
        }
    }

    private static void RestorePlacements(List<WordSlot> slots, SlotPlacement[] source)
    {
        for (var index = 0; index < slots.Count; index++)
        {
            slots[index].Restore(source[index]);
        }
    }

    private static void ShufflePrefix(int[] values, int count, Random random)
    {
        for (var index = count - 1; index > 0; index--)
        {
            var swapIndex = random.Next(index + 1);
            (values[index], values[swapIndex]) = (values[swapIndex], values[index]);
        }
    }

    private static int CountPlaced(List<WordSlot> slots)
    {
        var count = 0;
        for (var index = 0; index < slots.Count; index++)
        {
            if (slots[index].Placed)
            {
                count++;
            }
        }

        return count;
    }

    private static bool IsBetter(LayoutPoolItem left, LayoutPoolItem right) =>
        IsBetter(left.Placed, left.Crossings, left.Area, left.Squareness, right);

    private static bool IsBetter(LayoutStats left, LayoutStats right) =>
        IsBetter(
            left.Placed,
            left.Crossings,
            left.Area,
            left.Squareness,
            right.Placed,
            right.Crossings,
            right.Area,
            right.Squareness);

    private static bool IsBetter(
        int placed,
        int crossings,
        int area,
        int squareness,
        LayoutPoolItem best) =>
        IsBetter(placed, crossings, area, squareness, best.Placed, best.Crossings, best.Area, best.Squareness);

    private static bool IsBetter(
        int placed,
        int crossings,
        int area,
        int squareness,
        int bestPlaced,
        int bestCrossings,
        int bestArea,
        int bestSquareness)
    {
        if (placed != bestPlaced)
        {
            return placed > bestPlaced;
        }

        if (crossings != bestCrossings)
        {
            return crossings > bestCrossings;
        }

        if (area != bestArea)
        {
            return area < bestArea;
        }

        return squareness < bestSquareness;
    }

    private static bool IsBetterCore(LayoutStats left, LayoutStats right)
    {
        if (left.Placed != right.Placed)
        {
            return left.Placed > right.Placed;
        }

        if (left.Crossings != right.Crossings)
        {
            return left.Crossings > right.Crossings;
        }

        return left.Area < right.Area;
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
