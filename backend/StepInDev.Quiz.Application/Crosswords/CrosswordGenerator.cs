using System.Text;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public static class CrosswordGenerator
{
    private const int TopLayoutPoolSize = 8;
    private const int SingleCrossingTopK = 4;
    private const int LnsIterations = 32;
    private const int LnsIdleStop = 12;
    private const int HillClimbMaxPasses = 6;
    private const int RipUpFirstWordCandidates = 6;
    private const int RipUpBridgeExtra = 4;
    private const int TopMoveCapacity = RipUpFirstWordCandidates + RipUpBridgeExtra;
    private const int RelocateTopK = 6;
    private const int PairSampleRetries = 48;
    private const int ClusterCutSamples = 8;
    private const int UnplacedRepairPasses = 12;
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
        public int Placed { get; set; }
        public int Crossings { get; set; }
        public int Area { get; set; }
        public int Squareness { get; set; }
        public required string Signature { get; set; }
    }

    private sealed class LetterTable
    {
        private readonly char[] _sorted;

        private LetterTable(char[] sorted) => _sorted = sorted;

        public int Count => _sorted.Length;

        public static LetterTable FromSlots(List<WordSlot> slots)
        {
            var unique = new char[Math.Max(1, slots.Count * CrosswordLimits.MaxWordLength)];
            var count = 0;
            for (var slotIndex = 0; slotIndex < slots.Count; slotIndex++)
            {
                var word = slots[slotIndex].Answer;
                for (var index = 0; index < word.Length; index++)
                {
                    var letter = word[index];
                    var seen = false;
                    for (var existing = 0; existing < count; existing++)
                    {
                        if (unique[existing] != letter)
                        {
                            continue;
                        }

                        seen = true;
                        break;
                    }

                    if (seen)
                    {
                        continue;
                    }

                    unique[count++] = letter;
                }
            }

            var sorted = new char[count];
            Array.Copy(unique, sorted, count);
            Array.Sort(sorted);
            return new LetterTable(sorted);
        }

        public int IdOf(char letter) => Array.BinarySearch(_sorted, letter);
    }

    private sealed class SearchWorkspace
    {
        public SearchWorkspace(int wordCount, LetterTable letters)
        {
            Letters = letters;
            Original = new GridState(letters);
            PostRemove = new GridState(letters);
            SavedA = new GridState(letters);
            Scratch = new GridState(letters);
            ReinsertBest = new GridState(letters);
            BestEver = new GridState(letters);
            OriginalSlots = new SlotPlacement[wordCount];
            PostRemoveSlots = new SlotPlacement[wordCount];
            SavedASlots = new SlotPlacement[wordCount];
            ScratchSlots = new SlotPlacement[wordCount];
            ReinsertBestSlots = new SlotPlacement[wordCount];
            BestEverSlots = new SlotPlacement[wordCount];
            Moves = new List<Candidate>(64);
            ExtraMoves = new List<Candidate>(64);
            TopMoves = new Candidate[TopMoveCapacity];
            Order = new int[wordCount];
            SlotCounts = new int[wordCount];
            Rarity = new int[wordCount];
            LetterDemand = new int[letters.Count];
            LetterFreq = new int[letters.Count];
            Cluster = new int[4];
            Kick = new int[2];
        }

        public LetterTable Letters { get; }
        public GridState Original { get; }
        public GridState PostRemove { get; }
        public GridState SavedA { get; }
        public GridState Scratch { get; }
        public GridState ReinsertBest { get; }
        public GridState BestEver { get; }
        public SlotPlacement[] OriginalSlots { get; }
        public SlotPlacement[] PostRemoveSlots { get; }
        public SlotPlacement[] SavedASlots { get; }
        public SlotPlacement[] ScratchSlots { get; }
        public SlotPlacement[] ReinsertBestSlots { get; }
        public SlotPlacement[] BestEverSlots { get; }
        public List<Candidate> Moves { get; }
        public List<Candidate> ExtraMoves { get; }
        public Candidate[] TopMoves { get; }
        public int[] Order { get; }
        public int[] SlotCounts { get; }
        public int[] Rarity { get; }
        public int[] LetterDemand { get; }
        public int[] LetterFreq { get; }
        public int[] Cluster { get; }
        public int[] Kick { get; }
        public LayoutStats BestStats { get; set; }
    }

    private sealed class GridState
    {
        public const int Stride = CrosswordLimits.MaxGridSize * 3;
        private const int CellCount = Stride * Stride;
        private const int MaxOccupied = CrosswordLimits.MaxGridSize * CrosswordLimits.MaxGridSize;

        private readonly LetterTable _letters;
        private readonly int _letterCount;
        private readonly char[] _cells = new char[CellCount];
        private readonly short[] _acrossWordAt = new short[CellCount];
        private readonly short[] _downWordAt = new short[CellCount];
        private readonly int[] _occupiedRows = new int[MaxOccupied];
        private readonly int[] _occupiedCols = new int[MaxOccupied];
        private readonly int[] _letterCounts;
        private readonly int[][] _letterRows;
        private readonly int[][] _letterCols;
        private int _minRow;
        private int _maxRow;
        private int _minCol;
        private int _maxCol;
        private int _occupiedCount;
        private int _crossings;
        private bool _empty = true;

        public GridState(LetterTable letters)
        {
            _letters = letters;
            _letterCount = letters.Count;
            _letterCounts = new int[_letterCount];
            _letterRows = new int[_letterCount][];
            _letterCols = new int[_letterCount][];
            for (var letterId = 0; letterId < _letterCount; letterId++)
            {
                _letterRows[letterId] = new int[8];
                _letterCols[letterId] = new int[8];
            }

            Array.Fill(_acrossWordAt, (short)-1);
            Array.Fill(_downWordAt, (short)-1);
        }

        public int OccupiedCount => _occupiedCount;

        public int Crossings => _crossings;

        public GridState Clone()
        {
            var clone = new GridState(_letters);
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
            for (var letterId = 0; letterId < _letterCount; letterId++)
            {
                var count = other._letterCounts[letterId];
                _letterCounts[letterId] = count;
                if (count == 0)
                {
                    continue;
                }

                EnsureLetterCapacity(letterId, count);
                Array.Copy(other._letterRows[letterId], _letterRows[letterId], count);
                Array.Copy(other._letterCols[letterId], _letterCols[letterId], count);
            }
        }

        public void Clear()
        {
            Array.Clear(_cells);
            Array.Fill(_acrossWordAt, (short)-1);
            Array.Fill(_downWordAt, (short)-1);
            Array.Clear(_letterCounts);
            _minRow = 0;
            _maxRow = 0;
            _minCol = 0;
            _maxCol = 0;
            _occupiedCount = 0;
            _crossings = 0;
            _empty = true;
        }

        public int LetterIdOf(char letter) => _letters.IdOf(letter);

        public int OccupiedCountFor(int letterId) => _letterCounts[letterId];

        public int LetterRowAt(int letterId, int index) => _letterRows[letterId][index];

        public int LetterColumnAt(int letterId, int index) => _letterCols[letterId][index];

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
                    AddLetterCell(word[index], r, c);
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
                    var letter = _cells[cell];
                    _cells[cell] = '\0';
                    RemoveOccupied(r, c);
                    RemoveLetterCell(letter, r, c);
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

        private void AddLetterCell(char letter, int row, int column)
        {
            var letterId = _letters.IdOf(letter);
            if (letterId < 0)
            {
                return;
            }

            var count = _letterCounts[letterId];
            EnsureLetterCapacity(letterId, count + 1);
            _letterRows[letterId][count] = row;
            _letterCols[letterId][count] = column;
            _letterCounts[letterId] = count + 1;
        }

        private void RemoveLetterCell(char letter, int row, int column)
        {
            var letterId = _letters.IdOf(letter);
            if (letterId < 0)
            {
                return;
            }

            var rows = _letterRows[letterId];
            var cols = _letterCols[letterId];
            var count = _letterCounts[letterId];
            for (var index = 0; index < count; index++)
            {
                if (rows[index] != row || cols[index] != column)
                {
                    continue;
                }

                var last = count - 1;
                rows[index] = rows[last];
                cols[index] = cols[last];
                _letterCounts[letterId] = last;
                return;
            }
        }

        private void EnsureLetterCapacity(int letterId, int needed)
        {
            var rows = _letterRows[letterId];
            if (rows.Length >= needed)
            {
                return;
            }

            var size = rows.Length;
            while (size < needed)
            {
                size *= 2;
            }

            if (size > MaxOccupied)
            {
                size = MaxOccupied;
            }

            Array.Resize(ref _letterRows[letterId], size);
            Array.Resize(ref _letterCols[letterId], size);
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

        var canonical = CreateCanonicalSlots(entries);
        var letters = LetterTable.FromSlots(canonical);
        var overlapScores = LetterOverlapScores(canonical);
        var workspace = new SearchWorkspace(entries.Count, letters);
        var pool = new List<LayoutPoolItem>(TopLayoutPoolSize);
        var grid = new GridState(letters);
        for (var attempt = 0; attempt < CrosswordLimits.GenerationAttempts; attempt++)
        {
            var slots = CreateSlots(entries, random, attempt, overlapScores);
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

    private static void FillRarity(List<WordSlot> slots, SearchWorkspace workspace)
    {
        var letters = workspace.Letters;
        var freq = workspace.LetterFreq;
        Array.Clear(freq);
        for (var slotIndex = 0; slotIndex < slots.Count; slotIndex++)
        {
            var word = slots[slotIndex].Answer;
            for (var index = 0; index < word.Length; index++)
            {
                var letterId = letters.IdOf(word[index]);
                if (letterId >= 0)
                {
                    freq[letterId]++;
                }
            }
        }

        for (var slotIndex = 0; slotIndex < slots.Count; slotIndex++)
        {
            var word = slots[slotIndex].Answer;
            var score = word.Length * 16;
            for (var index = 0; index < word.Length; index++)
            {
                var duplicate = false;
                for (var previous = 0; previous < index; previous++)
                {
                    if (word[previous] != word[index])
                    {
                        continue;
                    }

                    duplicate = true;
                    break;
                }

                if (duplicate)
                {
                    continue;
                }

                var letterId = letters.IdOf(word[index]);
                if (letterId >= 0)
                {
                    score += 64 / Math.Max(1, freq[letterId]);
                }
            }

            workspace.Rarity[slotIndex] = score;
        }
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

    private static ConstructiveStrategy StrategyFor(int attempt)
    {
        if (attempt == 0)
        {
            return ConstructiveStrategy.Deterministic;
        }

        var bucket = attempt % 10;
        if (bucket < 3)
        {
            return ConstructiveStrategy.HardestFirst;
        }

        return bucket < 7 ? ConstructiveStrategy.WeaveAware : ConstructiveStrategy.Shuffled;
    }

    private static void RunConstructive(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        int attempt,
        SearchWorkspace workspace)
    {
        var strategy = StrategyFor(attempt);
        if (strategy == ConstructiveStrategy.Shuffled)
        {
            RunShuffledConstructive(slots, grid, random, workspace);
            return;
        }

        FillRarity(slots, workspace);
        var moves = workspace.Moves;
        while (true)
        {
            moves.Clear();
            CollectUnplacedMoves(slots, grid, moves);
            if (moves.Count == 0)
            {
                return;
            }

            var chosen = strategy switch
            {
                ConstructiveStrategy.Deterministic => PickDeterministic(moves, slots),
                ConstructiveStrategy.HardestFirst => PickHardestFirst(moves, slots, workspace, random),
                _ => PickWeaveAware(moves, slots, grid, workspace, random)
            };
            PlaceWord(slots[chosen.SlotIndex], chosen, grid);
        }
    }

    private static void RunShuffledConstructive(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace)
    {
        var moves = workspace.Moves;
        var order = workspace.Order;
        var subset = workspace.ExtraMoves;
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
                subset.Clear();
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

    private static void CollectUnplacedMovesExcept(
        List<WordSlot> slots,
        GridState grid,
        List<Candidate> moves,
        int skipA,
        int skipB)
    {
        for (var index = 0; index < slots.Count; index++)
        {
            if (!slots[index].Placed && index != skipA && index != skipB)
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
        var slotStart = candidates.Count;
        for (var wordIndex = 0; wordIndex < word.Length; wordIndex++)
        {
            var letterId = grid.LetterIdOf(word[wordIndex]);
            if (letterId < 0)
            {
                continue;
            }

            var occupied = grid.OccupiedCountFor(letterId);
            for (var cellIndex = 0; cellIndex < occupied; cellIndex++)
            {
                var letterRow = grid.LetterRowAt(letterId, cellIndex);
                var letterCol = grid.LetterColumnAt(letterId, cellIndex);
                var hasAcross = grid.WordAt(letterRow, letterCol, CrosswordDirection.Across) >= 0;
                var hasDown = grid.WordAt(letterRow, letterCol, CrosswordDirection.Down) >= 0;
                if (!hasAcross)
                {
                    TryAddCandidate(
                        candidates,
                        slot,
                        grid,
                        letterRow,
                        letterCol - wordIndex,
                        CrosswordDirection.Across,
                        wordIndex,
                        slotStart);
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
                        wordIndex,
                        slotStart);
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
        int forcedCrossingIndex,
        int slotStart)
    {
        for (var index = slotStart; index < candidates.Count; index++)
        {
            var existing = candidates[index];
            if (existing.Row == row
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

    private static Candidate PickHardestFirst(
        List<Candidate> moves,
        List<WordSlot> slots,
        SearchWorkspace workspace,
        Random random)
    {
        var maxCrossings = MaxCrossings(moves);
        var counts = workspace.SlotCounts;
        Array.Clear(counts);
        for (var index = 0; index < moves.Count; index++)
        {
            if (moves[index].Crossings == maxCrossings)
            {
                counts[moves[index].SlotIndex]++;
            }
        }

        var chosenSlot = -1;
        var bestScore = int.MinValue;
        for (var index = 0; index < slots.Count; index++)
        {
            if (counts[index] == 0)
            {
                continue;
            }

            var score = maxCrossings == 1
                ? (slots[index].Answer.Length * 8) + (workspace.Rarity[index] / 4) - counts[index]
                : (slots[index].Answer.Length * 8) + (workspace.Rarity[index] / 4);
            if (chosenSlot >= 0 && score < bestScore)
            {
                continue;
            }

            if (chosenSlot >= 0
                && score == bestScore
                && CompareHardness(slots[index], workspace.Rarity[index], slots[chosenSlot], workspace.Rarity[chosenSlot]) >= 0)
            {
                continue;
            }

            chosenSlot = index;
            bestScore = score;
        }

        var subset = workspace.ExtraMoves;
        subset.Clear();
        for (var index = 0; index < moves.Count; index++)
        {
            if (moves[index].SlotIndex == chosenSlot && moves[index].Crossings == maxCrossings)
            {
                subset.Add(moves[index]);
            }
        }

        return maxCrossings >= 2
            ? PickBestTiedRandom(subset, random)
            : PickTopKCompact(subset, random);
    }

    private static Candidate PickWeaveAware(
        List<Candidate> moves,
        List<WordSlot> slots,
        GridState grid,
        SearchWorkspace workspace,
        Random random)
    {
        if (MaxCrossings(moves) >= 2)
        {
            return PickBestTiedRandom(moves, random);
        }

        FillUnplacedLetterDemand(slots, workspace);
        var bestArea = int.MaxValue;
        var bestSquareness = int.MaxValue;
        for (var index = 0; index < moves.Count; index++)
        {
            var move = moves[index];
            if (move.Area < bestArea || (move.Area == bestArea && move.Squareness < bestSquareness))
            {
                bestArea = move.Area;
                bestSquareness = move.Squareness;
            }
        }

        var areaLimit = bestArea + WeaveAreaSlack;
        var squareLimit = bestSquareness + WeaveSquarenessSlack;
        var bestWeave = int.MinValue;
        var subset = workspace.ExtraMoves;
        subset.Clear();
        for (var index = 0; index < moves.Count; index++)
        {
            var move = moves[index];
            if (move.Area > areaLimit || move.Squareness > squareLimit)
            {
                continue;
            }

            var weave = WeaveScore(move, slots[move.SlotIndex], grid, workspace);
            if (weave > bestWeave)
            {
                bestWeave = weave;
                subset.Clear();
                subset.Add(move);
            }
            else if (weave == bestWeave)
            {
                subset.Add(move);
            }
        }

        return subset.Count == 0
            ? PickTopKCompact(moves, random)
            : subset[random.Next(subset.Count)];
    }

    private static void FillUnplacedLetterDemand(List<WordSlot> slots, SearchWorkspace workspace)
    {
        var demand = workspace.LetterDemand;
        Array.Clear(demand);
        var letters = workspace.Letters;
        for (var slotIndex = 0; slotIndex < slots.Count; slotIndex++)
        {
            if (slots[slotIndex].Placed)
            {
                continue;
            }

            var word = slots[slotIndex].Answer;
            for (var index = 0; index < word.Length; index++)
            {
                var letterId = letters.IdOf(word[index]);
                if (letterId >= 0)
                {
                    demand[letterId]++;
                }
            }
        }
    }

    private static int WeaveScore(Candidate move, WordSlot slot, GridState grid, SearchWorkspace workspace)
    {
        var score = 0;
        var word = slot.Answer;
        var demand = workspace.LetterDemand;
        var letters = workspace.Letters;
        for (var index = 0; index < word.Length; index++)
        {
            var (row, column) = CellAt(move.Row, move.Column, move.Direction, index);
            if (grid.TryGet(row, column, out _))
            {
                continue;
            }

            var letterId = letters.IdOf(word[index]);
            if (letterId >= 0)
            {
                score += demand[letterId];
            }

            score += ParallelBridgeScore(grid, row, column, move.Direction, word[index], letters, demand);
        }

        return score;
    }

    private static int ParallelBridgeScore(
        GridState grid,
        int row,
        int column,
        CrosswordDirection direction,
        char letter,
        LetterTable letters,
        int[] demand)
    {
        var score = 0;
        for (var distance = 2; distance <= 3; distance++)
        {
            score += ParallelCellScore(
                grid,
                Perpendicular(row, column, direction, distance),
                letter,
                letters,
                demand,
                distance);
            score += ParallelCellScore(
                grid,
                Perpendicular(row, column, direction, -distance),
                letter,
                letters,
                demand,
                distance);
        }

        return score;
    }

    private static int ParallelCellScore(
        GridState grid,
        (int Row, int Column) cell,
        char letter,
        LetterTable letters,
        int[] demand,
        int distance)
    {
        if (!grid.TryGet(cell.Row, cell.Column, out var parallel))
        {
            return 0;
        }

        var score = 1;
        if (parallel == letter)
        {
            score = 6;
        }
        else if (distance == 2)
        {
            score = 3;
        }

        var letterId = letters.IdOf(parallel);
        if (letterId >= 0 && demand[letterId] > 0)
        {
            score++;
        }

        return score;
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
                OverwritePoolItem(pool[index], slots, grid, stats, signature);
            }

            return;
        }

        if (pool.Count < TopLayoutPoolSize)
        {
            pool.Add(CreatePoolItem(slots, grid, stats, signature));
            return;
        }

        OverwritePoolItem(pool[worstIndex], slots, grid, stats, signature);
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

    private static void OverwritePoolItem(
        LayoutPoolItem item,
        List<WordSlot> slots,
        GridState grid,
        in LayoutStats stats,
        string signature)
    {
        item.Grid.CopyFrom(grid);
        item.Slots = CloneSlots(slots);
        item.Placed = stats.Placed;
        item.Crossings = stats.Crossings;
        item.Area = stats.Area;
        item.Squareness = stats.Squareness;
        item.Signature = signature;
    }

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

    private static LayoutPoolItem RefinePool(List<LayoutPoolItem> pool, Random random, SearchWorkspace workspace)
    {
        var best = pool[0];
        for (var index = 0; index < pool.Count; index++)
        {
            RefineLayout(pool[index], random, workspace);
            if (index == 0 || IsBetter(pool[index], best))
            {
                best = pool[index];
            }
        }

        return best;
    }

    private static void RefineLayout(LayoutPoolItem item, Random random, SearchWorkspace workspace)
    {
        FillRarity(item.Slots, workspace);
        RunLocalSearch(item.Slots, item.Grid, random, workspace);
        RecenterIfNeeded(item.Slots, item.Grid);
        RefreshStats(item);
    }

    private static void RunLocalSearch(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace)
    {
        RelocateHillClimb(slots, grid, random, workspace);
        CaptureBest(slots, grid, workspace, ReadStats(slots, grid));

        if (CountPlaced(slots) < slots.Count)
        {
            var repairMisses = 0;
            for (var repair = 0; repair < UnplacedRepairPasses; repair++)
            {
                if (!TryUnplacedFirstRepair(slots, grid, random, workspace))
                {
                    repairMisses++;
                    if (repairMisses >= 3)
                    {
                        break;
                    }

                    continue;
                }

                repairMisses = 0;
                RelocateHillClimb(slots, grid, random, workspace);
                ConsiderBest(slots, grid, workspace);
            }
        }

        var idle = 0;
        for (var iteration = 0; iteration < LnsIterations; iteration++)
        {
            RecenterIfNeeded(slots, grid);
            SearchMove result;
            if (CountPlaced(slots) < slots.Count && TryUnplacedFirstRepair(slots, grid, random, workspace))
            {
                result = SearchMove.Better;
            }
            else if (iteration % 3 == 2)
            {
                result = TryRipUpCluster(slots, grid, random, workspace);
            }
            else
            {
                result = TryRipUpPair(slots, grid, random, workspace);
            }

            if (result == SearchMove.Failed)
            {
                idle++;
                if (idle >= LnsIdleStop)
                {
                    break;
                }

                continue;
            }

            RelocateHillClimb(slots, grid, random, workspace);
            var bestImproved = ConsiderBest(slots, grid, workspace);
            if (result == SearchMove.Better || bestImproved)
            {
                idle = 0;
            }
            else
            {
                idle++;
            }

            if (idle >= LnsIdleStop)
            {
                break;
            }
        }

        RestoreBest(slots, grid, workspace);
        TryPlaceUnplaced(slots, grid, random, workspace);
        RecenterIfNeeded(slots, grid);
    }

    private static void CaptureBest(
        List<WordSlot> slots,
        GridState grid,
        SearchWorkspace workspace,
        in LayoutStats stats)
    {
        workspace.BestEver.CopyFrom(grid);
        CapturePlacements(slots, workspace.BestEverSlots);
        workspace.BestStats = stats;
    }

    private static bool ConsiderBest(List<WordSlot> slots, GridState grid, SearchWorkspace workspace)
    {
        var stats = ReadStats(slots, grid);
        if (!IsBetter(stats, workspace.BestStats))
        {
            return false;
        }

        CaptureBest(slots, grid, workspace, stats);
        return true;
    }

    private static void RestoreBest(List<WordSlot> slots, GridState grid, SearchWorkspace workspace)
    {
        grid.CopyFrom(workspace.BestEver);
        RestorePlacements(slots, workspace.BestEverSlots);
    }

    private static void RelocateHillClimb(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace)
    {
        var order = workspace.Order;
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

        TryPlaceUnplaced(slots, grid, random, workspace);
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
        RemoveWord(slot, grid, slots);
        workspace.Moves.Clear();
        FindCandidates(slot, grid, workspace.Moves);
        if (workspace.Moves.Count == 0)
        {
            PlaceWord(slot, oldRow, oldColumn, oldDirection, grid);
            return false;
        }

        if (allPlaced)
        {
            PlaceWord(slot, PickBestTiedRandom(workspace.Moves, random), grid);
            if (IsBetterCore(ReadStats(slots, grid), before))
            {
                return true;
            }

            RemoveWord(slot, grid, slots);
            PlaceWord(slot, oldRow, oldColumn, oldDirection, grid);
            return false;
        }

        workspace.Scratch.CopyFrom(grid);
        CapturePlacements(slots, workspace.ScratchSlots);
        var topCount = CollectTopGreedy(workspace.Moves, workspace.TopMoves, RelocateTopK);
        var found = false;
        var bestStats = before;
        for (var index = 0; index < topCount; index++)
        {
            grid.CopyFrom(workspace.Scratch);
            RestorePlacements(slots, workspace.ScratchSlots);
            PlaceWord(slot, workspace.TopMoves[index], grid);
            TryPlaceUnplaced(slots, grid, random, workspace);
            var stats = ReadStats(slots, grid);
            if (!IsBetterCore(stats, bestStats))
            {
                continue;
            }

            found = true;
            bestStats = stats;
            workspace.ReinsertBest.CopyFrom(grid);
            CapturePlacements(slots, workspace.ReinsertBestSlots);
            if (stats.Placed > before.Placed)
            {
                break;
            }
        }

        if (found)
        {
            grid.CopyFrom(workspace.ReinsertBest);
            RestorePlacements(slots, workspace.ReinsertBestSlots);
            return true;
        }

        grid.CopyFrom(workspace.Scratch);
        RestorePlacements(slots, workspace.ScratchSlots);
        PlaceWord(slot, oldRow, oldColumn, oldDirection, grid);
        return false;
    }

    private static SearchMove TryRipUpPair(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace)
    {
        if (!TryPickRemovablePair(slots, grid, random, out var first, out var second))
        {
            return SearchMove.Failed;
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
        if (preferA)
        {
            grid.CopyFrom(workspace.SavedA);
            RestorePlacements(slots, workspace.SavedASlots);
        }

        var move = ClassifyMove(chosen, original, SameLayout(slots, workspace.OriginalSlots));
        if (move == SearchMove.Failed)
        {
            grid.CopyFrom(workspace.Original);
            RestorePlacements(slots, workspace.OriginalSlots);
            return SearchMove.Failed;
        }

        return move;
    }

    private static bool TryPickRemovablePair(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        out int first,
        out int second)
    {
        first = -1;
        second = -1;
        for (var sample = 0; sample < PairSampleRetries; sample++)
        {
            first = PickLowCrossingWord(slots, grid, random, exceptIndex: -1);
            if (first < 0)
            {
                return false;
            }

            second = PickSecondWord(slots, grid, random, first);
            if (second >= 0 && second != first && CanSafelyRemove(slots, grid, first, second))
            {
                return true;
            }
        }

        return false;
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

        var haveBest = false;
        var bestIsNoOp = false;
        var bestStats = default(LayoutStats);
        if (CountPlaced(slots) < slots.Count - 2)
        {
            TryPlaceUnplacedExcept(slots, grid, random, workspace, indexA, indexB);
            TryPlaceSlot(slots[indexA], grid, random, workspace);
            TryPlaceSlot(slots[indexB], grid, random, workspace);
            TryPlaceUnplaced(slots, grid, random, workspace);
            ConsiderReinsert(slots, grid, workspace, ref haveBest, ref bestIsNoOp, ref bestStats);
            grid.CopyFrom(workspace.Scratch);
            RestorePlacements(slots, workspace.ScratchSlots);
        }

        workspace.Moves.Clear();
        if (grid.OccupiedCount > 0)
        {
            FindCandidates(slots[indexA], grid, workspace.Moves);
        }

        if (workspace.Moves.Count == 0)
        {
            TryPlaceSlot(slots[indexA], grid, random, workspace);
            TryPlaceSlot(slots[indexB], grid, random, workspace);
            TryPlaceUnplaced(slots, grid, random, workspace);
            ConsiderReinsert(slots, grid, workspace, ref haveBest, ref bestIsNoOp, ref bestStats);
            grid.CopyFrom(workspace.ReinsertBest);
            RestorePlacements(slots, workspace.ReinsertBestSlots);
            return bestStats;
        }

        var topCount = CollectTopGreedy(workspace.Moves, workspace.TopMoves, RipUpFirstWordCandidates);
        var extraCount = CollectBridgeExtras(slots, grid, workspace, indexA, indexB, topCount);
        var candidateCount = topCount + extraCount;
        for (var index = 0; index < candidateCount; index++)
        {
            grid.CopyFrom(workspace.Scratch);
            RestorePlacements(slots, workspace.ScratchSlots);
            PlaceWord(slots[indexA], workspace.TopMoves[index], grid);
            TryPlaceSlot(slots[indexB], grid, random, workspace);
            TryPlaceUnplaced(slots, grid, random, workspace);
            ConsiderReinsert(slots, grid, workspace, ref haveBest, ref bestIsNoOp, ref bestStats);
        }

        grid.CopyFrom(workspace.ReinsertBest);
        RestorePlacements(slots, workspace.ReinsertBestSlots);
        return bestStats;
    }

    private static void ConsiderReinsert(
        List<WordSlot> slots,
        GridState grid,
        SearchWorkspace workspace,
        ref bool haveBest,
        ref bool bestIsNoOp,
        ref LayoutStats bestStats)
    {
        var stats = ReadStats(slots, grid);
        var noOp = SameLayout(slots, workspace.OriginalSlots);
        if (noOp)
        {
            if (haveBest)
            {
                return;
            }

            haveBest = true;
            bestIsNoOp = true;
            bestStats = stats;
            workspace.ReinsertBest.CopyFrom(grid);
            CapturePlacements(slots, workspace.ReinsertBestSlots);
            return;
        }

        if (haveBest
            && !IsBetter(stats, bestStats)
            && !(bestIsNoOp
                && stats.Placed >= bestStats.Placed
                && stats.Crossings >= bestStats.Crossings
                && stats.Area <= bestStats.Area))
        {
            return;
        }

        haveBest = true;
        bestIsNoOp = false;
        bestStats = stats;
        workspace.ReinsertBest.CopyFrom(grid);
        CapturePlacements(slots, workspace.ReinsertBestSlots);
    }

    private static int CollectBridgeExtras(
        List<WordSlot> slots,
        GridState grid,
        SearchWorkspace workspace,
        int indexA,
        int indexB,
        int topCount)
    {
        workspace.ExtraMoves.Clear();
        FindCandidates(slots[indexB], grid, workspace.ExtraMoves);
        var baseline = MaxCrossings(workspace.ExtraMoves);
        var extraCount = 0;
        var slotA = slots[indexA];
        for (var index = topCount;
             index < workspace.Moves.Count && extraCount < RipUpBridgeExtra;
             index++)
        {
            var move = workspace.Moves[index];
            PlaceWord(slotA, move, grid);
            workspace.ExtraMoves.Clear();
            FindCandidates(slots[indexB], grid, workspace.ExtraMoves);
            var after = MaxCrossings(workspace.ExtraMoves);
            RemoveWord(slotA, grid, slots);
            if (after < 2 || after <= baseline)
            {
                continue;
            }

            workspace.TopMoves[topCount + extraCount] = move;
            extraCount++;
        }

        return extraCount;
    }

    private static SearchMove TryRipUpCluster(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace)
    {
        var clusterSize = 0;
        if (!TryBuildCutCluster(slots, grid, random, workspace, ref clusterSize)
            && !TryBuildLowCrossingCluster(slots, grid, random, workspace, ref clusterSize))
        {
            return SearchMove.Failed;
        }

        var original = ReadStats(slots, grid);
        workspace.Original.CopyFrom(grid);
        CapturePlacements(slots, workspace.OriginalSlots);
        for (var index = 0; index < clusterSize; index++)
        {
            RemoveWord(slots[workspace.Cluster[index]], grid, slots);
        }

        workspace.PostRemove.CopyFrom(grid);
        CapturePlacements(slots, workspace.PostRemoveSlots);

        var haveBest = false;
        var bestStats = original;
        for (var variant = 0; variant < 3; variant++)
        {
            grid.CopyFrom(workspace.PostRemove);
            RestorePlacements(slots, workspace.PostRemoveSlots);
            if (grid.OccupiedCount == 0)
            {
                var seed = FirstUnplaced(slots);
                if (seed >= 0)
                {
                    PlaceFirst(slots[seed], grid);
                }
            }

            if (variant == 0)
            {
                TryPlaceUnplacedHardest(slots, grid, random, workspace, skipA: -1, skipB: -1);
            }
            else if (variant == 1)
            {
                TryPlaceUnplaced(slots, grid, random, workspace);
            }
            else
            {
                RunShuffledConstructive(slots, grid, random, workspace);
            }

            TryPlaceUnplaced(slots, grid, random, workspace);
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

        if (!haveBest)
        {
            grid.CopyFrom(workspace.Original);
            RestorePlacements(slots, workspace.OriginalSlots);
            return SearchMove.Failed;
        }

        grid.CopyFrom(workspace.ReinsertBest);
        RestorePlacements(slots, workspace.ReinsertBestSlots);
        var move = ClassifyMove(bestStats, original, SameLayout(slots, workspace.OriginalSlots));
        if (move == SearchMove.Failed)
        {
            grid.CopyFrom(workspace.Original);
            RestorePlacements(slots, workspace.OriginalSlots);
            return SearchMove.Failed;
        }

        return move;
    }

    private static bool TryBuildCutCluster(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace,
        ref int clusterSize)
    {
        var placedCount = FillShuffledPlaced(slots, workspace.Order, random);
        if (placedCount < 4)
        {
            return false;
        }

        var samples = Math.Min(ClusterCutSamples, placedCount);
        for (var sample = 0; sample < samples; sample++)
        {
            if (TryCutClusterFrom(slots, grid, workspace.Order[sample], workspace.Cluster, out clusterSize))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryCutClusterFrom(
        List<WordSlot> slots,
        GridState grid,
        int cut,
        int[] cluster,
        out int clusterSize)
    {
        clusterSize = 0;
        Span<int> skipCut = stackalloc int[1];
        skipCut[0] = cut;
        if (RemainingWordsConnected(slots, grid, skipCut))
        {
            return false;
        }

        Span<bool> visited = stackalloc bool[slots.Count];
        visited[cut] = true;
        for (var index = 0; index < slots.Count; index++)
        {
            if (!slots[index].Placed)
            {
                visited[index] = true;
            }
        }

        var bestCount = 0;
        Span<int> bestMembers = stackalloc int[3];
        Span<int> members = stackalloc int[slots.Count];
        for (var index = 0; index < slots.Count; index++)
        {
            if (visited[index])
            {
                continue;
            }

            var count = BfsCollect(slots, grid, index, skipCut, visited, members);
            if (count is < 1 or > 3)
            {
                continue;
            }

            if (bestCount != 0 && count >= bestCount)
            {
                continue;
            }

            bestCount = count;
            for (var member = 0; member < count; member++)
            {
                bestMembers[member] = members[member];
            }
        }

        if (bestCount == 0)
        {
            return false;
        }

        cluster[0] = cut;
        for (var member = 0; member < bestCount; member++)
        {
            cluster[1 + member] = bestMembers[member];
        }

        clusterSize = 1 + bestCount;
        return CanSafelyRemove(slots, grid, cluster.AsSpan(0, clusterSize));
    }

    private static int BfsCollect(
        List<WordSlot> slots,
        GridState grid,
        int start,
        ReadOnlySpan<int> skip,
        Span<bool> visited,
        Span<int> members)
    {
        Span<int> queue = stackalloc int[slots.Count];
        var head = 0;
        var tail = 0;
        visited[start] = true;
        queue[tail++] = start;
        var count = 0;
        while (head < tail)
        {
            var index = queue[head++];
            members[count++] = index;
            EnqueueNeighbors(slots[index], grid, skip, visited, queue, ref tail);
        }

        return count;
    }

    private static bool TryBuildLowCrossingCluster(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace,
        ref int clusterSize)
    {
        if (CountPlaced(slots) < 4)
        {
            return false;
        }

        var seed = PickLowCrossingWord(slots, grid, random, exceptIndex: -1);
        if (seed < 0)
        {
            return false;
        }

        Span<int> neighbors = stackalloc int[slots.Count];
        var neighborCount = CollectNeighbors(slots[seed], grid, neighbors);
        SortByCrossings(slots, grid, neighbors, neighborCount);

        var cluster = workspace.Cluster;
        cluster[0] = seed;
        var size = 1;
        for (var index = 0; index < neighborCount && size < 4; index++)
        {
            cluster[size++] = neighbors[index];
        }

        for (var sample = 0; size < 3 && sample < PairSampleRetries; sample++)
        {
            var extra = PickLowCrossingWord(slots, grid, random, exceptIndex: cluster[0]);
            if (extra < 0 || ContainsIndex(cluster.AsSpan(0, size), extra))
            {
                continue;
            }

            cluster[size++] = extra;
        }

        if (size is < 3 or > 4)
        {
            return false;
        }

        if (!CanSafelyRemove(slots, grid, cluster.AsSpan(0, size)))
        {
            return false;
        }

        clusterSize = size;
        return true;
    }

    private static void SortByCrossings(List<WordSlot> slots, GridState grid, Span<int> indices, int count)
    {
        for (var index = 1; index < count; index++)
        {
            var slotIndex = indices[index];
            var crossing = CountWordCrossings(slots[slotIndex], grid);
            var insert = index;
            while (insert > 0 && CountWordCrossings(slots[indices[insert - 1]], grid) > crossing)
            {
                indices[insert] = indices[insert - 1];
                insert--;
            }

            indices[insert] = slotIndex;
        }
    }

    private static bool TryUnplacedFirstRepair(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace)
    {
        if (CountPlaced(slots) == slots.Count)
        {
            return false;
        }

        var original = ReadStats(slots, grid);
        workspace.Original.CopyFrom(grid);
        CapturePlacements(slots, workspace.OriginalSlots);
        var found = false;
        var bestStats = original;
        for (var sample = 0; sample < 4; sample++)
        {
            grid.CopyFrom(workspace.Original);
            RestorePlacements(slots, workspace.OriginalSlots);
            if (!TryPickKickWords(slots, grid, random, workspace, out var kickCount))
            {
                break;
            }

            for (var index = 0; index < kickCount; index++)
            {
                RemoveWord(slots[workspace.Kick[index]], grid, slots);
            }

            workspace.PostRemove.CopyFrom(grid);
            CapturePlacements(slots, workspace.PostRemoveSlots);

            var kickA = workspace.Kick[0];
            var kickB = kickCount > 1 ? workspace.Kick[1] : -1;
            var hardest = HardestUnplacedWithMoves(slots, grid, workspace, kickA, kickB);
            var topCount = 0;
            if (hardest >= 0)
            {
                workspace.Moves.Clear();
                FindCandidates(slots[hardest], grid, workspace.Moves);
                topCount = CollectTopGreedy(workspace.Moves, workspace.TopMoves, TopMoveCapacity);
            }

            var attempts = Math.Max(1, topCount);
            for (var index = 0; index < attempts; index++)
            {
                grid.CopyFrom(workspace.PostRemove);
                RestorePlacements(slots, workspace.PostRemoveSlots);
                if (hardest >= 0 && topCount > 0)
                {
                    PlaceWord(slots[hardest], workspace.TopMoves[index], grid);
                }

                TryPlaceUnplacedHardest(slots, grid, random, workspace, kickA, kickB);
                TryPlaceUnplaced(slots, grid, random, workspace);
                var stats = ReadStats(slots, grid);
                if (!IsBetterCore(stats, bestStats))
                {
                    continue;
                }

                found = true;
                bestStats = stats;
                workspace.ReinsertBest.CopyFrom(grid);
                CapturePlacements(slots, workspace.ReinsertBestSlots);
                if (stats.Placed > original.Placed)
                {
                    grid.CopyFrom(workspace.ReinsertBest);
                    RestorePlacements(slots, workspace.ReinsertBestSlots);
                    return true;
                }
            }
        }

        if (!found)
        {
            grid.CopyFrom(workspace.Original);
            RestorePlacements(slots, workspace.OriginalSlots);
            return false;
        }

        grid.CopyFrom(workspace.ReinsertBest);
        RestorePlacements(slots, workspace.ReinsertBestSlots);
        return true;
    }

    private static bool TryPickKickWords(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace,
        out int kickCount)
    {
        var placed = CountPlaced(slots);
        var longUnplaced = false;
        for (var index = 0; index < slots.Count; index++)
        {
            if (!slots[index].Placed && slots[index].Answer.Length >= 10)
            {
                longUnplaced = true;
                break;
            }
        }

        kickCount = placed >= 4 && (longUnplaced || random.Next(2) == 0) ? 2 : 1;
        for (var sample = 0; sample < PairSampleRetries; sample++)
        {
            var first = PickKickWord(slots, grid, random, workspace, exceptIndex: -1);
            if (first < 0)
            {
                return false;
            }

            if (kickCount == 1)
            {
                if (!CanSafelyRemove(slots, grid, first, skipB: -1))
                {
                    continue;
                }

                workspace.Kick[0] = first;
                return true;
            }

            var second = PickKickWord(slots, grid, random, workspace, exceptIndex: first);
            if (second < 0 || second == first || !CanSafelyRemove(slots, grid, first, second))
            {
                continue;
            }

            workspace.Kick[0] = first;
            workspace.Kick[1] = second;
            return true;
        }

        if (kickCount == 2)
        {
            kickCount = 1;
            var first = PickKickWord(slots, grid, random, workspace, exceptIndex: -1);
            if (first >= 0 && CanSafelyRemove(slots, grid, first, skipB: -1))
            {
                workspace.Kick[0] = first;
                return true;
            }
        }

        return false;
    }

    private static int PickKickWord(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace,
        int exceptIndex)
    {
        var total = 0;
        for (var index = 0; index < slots.Count; index++)
        {
            if (slots[index].Placed && index != exceptIndex)
            {
                total += KickWeight(slots[index], grid, workspace.Rarity[index]);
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

            cumulative += KickWeight(slots[index], grid, workspace.Rarity[index]);
            if (dart < cumulative)
            {
                return index;
            }
        }

        return -1;
    }

    private static int KickWeight(WordSlot slot, GridState grid, int rarity)
    {
        var weight = 1 + Math.Max(0, 6 - slot.Answer.Length);
        weight += Math.Max(0, 8 - (rarity / 16));
        grid.GetBounds(out var minRow, out var maxRow, out var minCol, out var maxCol);
        var rows = maxRow - minRow + 1;
        var columns = maxCol - minCol + 1;
        var pinRows = rows >= CrosswordLimits.MaxGridSize - 1;
        var pinCols = columns >= CrosswordLimits.MaxGridSize - 1;
        if (!pinRows && !pinCols)
        {
            return weight;
        }

        var touchesMinRow = false;
        var touchesMaxRow = false;
        var touchesMinCol = false;
        var touchesMaxCol = false;
        for (var index = 0; index < slot.Answer.Length; index++)
        {
            var (row, column) = CellAt(slot.Row, slot.Column, slot.Direction, index);
            touchesMinRow |= row == minRow;
            touchesMaxRow |= row == maxRow;
            touchesMinCol |= column == minCol;
            touchesMaxCol |= column == maxCol;
        }

        if (pinRows && (touchesMinRow || touchesMaxRow))
        {
            weight += 12;
        }

        if (pinCols && (touchesMinCol || touchesMaxCol))
        {
            weight += 12;
        }

        return weight;
    }

    private static int HardestUnplacedWithMoves(
        List<WordSlot> slots,
        GridState grid,
        SearchWorkspace workspace,
        int skipA,
        int skipB)
    {
        workspace.Moves.Clear();
        CollectUnplacedMovesExcept(slots, grid, workspace.Moves, skipA, skipB);
        if (workspace.Moves.Count == 0)
        {
            return -1;
        }

        var counts = workspace.SlotCounts;
        Array.Clear(counts);
        for (var index = 0; index < workspace.Moves.Count; index++)
        {
            counts[workspace.Moves[index].SlotIndex] = 1;
        }

        var best = -1;
        for (var index = 0; index < slots.Count; index++)
        {
            if (counts[index] == 0)
            {
                continue;
            }

            if (best < 0 || CompareHardness(slots[index], workspace.Rarity[index], slots[best], workspace.Rarity[best]) < 0)
            {
                best = index;
            }
        }

        return best;
    }

    private static int CompareHardness(WordSlot left, int leftRarity, WordSlot right, int rightRarity)
    {
        var comparison = right.Answer.Length.CompareTo(left.Answer.Length);
        if (comparison != 0)
        {
            return comparison;
        }

        comparison = rightRarity.CompareTo(leftRarity);
        return comparison != 0 ? comparison : string.CompareOrdinal(left.Answer, right.Answer);
    }

    private static int CollectTopGreedy(List<Candidate> moves, Candidate[] dest, int max)
    {
        moves.Sort(CompareGreedy);
        var count = Math.Min(max, moves.Count);
        for (var index = 0; index < count; index++)
        {
            dest[index] = moves[index];
        }

        return count;
    }

    private static void TryPlaceSlot(WordSlot slot, GridState grid, Random random, SearchWorkspace workspace)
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

        workspace.Moves.Clear();
        FindCandidates(slot, grid, workspace.Moves);
        if (workspace.Moves.Count == 0)
        {
            return;
        }

        PlaceWord(slot, PickBestTiedRandom(workspace.Moves, random), grid);
    }

    private static void TryPlaceUnplaced(List<WordSlot> slots, GridState grid, Random random, SearchWorkspace workspace)
    {
        var moves = workspace.Moves;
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

    private static void TryPlaceUnplacedExcept(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace,
        int skipA,
        int skipB)
    {
        var moves = workspace.Moves;
        while (true)
        {
            moves.Clear();
            CollectUnplacedMovesExcept(slots, grid, moves, skipA, skipB);
            if (moves.Count == 0)
            {
                return;
            }

            var chosen = PickBestTiedRandom(moves, random);
            PlaceWord(slots[chosen.SlotIndex], chosen, grid);
        }
    }

    private static void TryPlaceUnplacedHardest(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace,
        int skipA,
        int skipB)
    {
        var moves = workspace.Moves;
        var subset = workspace.ExtraMoves;
        while (true)
        {
            moves.Clear();
            CollectUnplacedMovesExcept(slots, grid, moves, skipA, skipB);
            if (moves.Count == 0)
            {
                return;
            }

            var counts = workspace.SlotCounts;
            Array.Clear(counts);
            for (var index = 0; index < moves.Count; index++)
            {
                counts[moves[index].SlotIndex] = 1;
            }

            var chosenSlot = -1;
            for (var index = 0; index < slots.Count; index++)
            {
                if (counts[index] == 0)
                {
                    continue;
                }

                if (chosenSlot < 0
                    || CompareHardness(slots[index], workspace.Rarity[index], slots[chosenSlot], workspace.Rarity[chosenSlot]) < 0)
                {
                    chosenSlot = index;
                }
            }

            subset.Clear();
            for (var index = 0; index < moves.Count; index++)
            {
                if (moves[index].SlotIndex == chosenSlot)
                {
                    subset.Add(moves[index]);
                }
            }

            PlaceWord(slots[chosenSlot], PickBestTiedRandom(subset, random), grid);
        }
    }

    private static int FillPlacedOrder(List<WordSlot> slots, GridState grid, int[] order, Random random)
    {
        var count = FillShuffledPlaced(slots, order, random);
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

    private static int FillShuffledPlaced(List<WordSlot> slots, int[] order, Random random)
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
        return count;
    }

    private static int FirstUnplaced(List<WordSlot> slots)
    {
        for (var index = 0; index < slots.Count; index++)
        {
            if (!slots[index].Placed)
            {
                return index;
            }
        }

        return -1;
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
        Span<int> neighbors = stackalloc int[slot.Answer.Length];
        var count = CollectNeighbors(slot, grid, neighbors);
        return count == 0 ? -1 : neighbors[random.Next(count)];
    }

    private static int CollectNeighbors(WordSlot slot, GridState grid, Span<int> dest)
    {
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
                if (dest[existing] != other)
                {
                    continue;
                }

                seen = true;
                break;
            }

            if (seen)
            {
                continue;
            }

            dest[count++] = other;
        }

        return count;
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
        if (skipB < 0)
        {
            Span<int> skip = stackalloc int[1];
            skip[0] = skipA;
            return CanSafelyRemove(slots, grid, skip);
        }

        Span<int> both = stackalloc int[2];
        both[0] = skipA;
        both[1] = skipB;
        return CanSafelyRemove(slots, grid, both);
    }

    private static bool CanSafelyRemove(List<WordSlot> slots, GridState grid, ReadOnlySpan<int> skip)
    {
        for (var index = 0; index < skip.Length; index++)
        {
            if (WouldLeaveOrphanAdjacency(slots[skip[index]], grid, skip))
            {
                return false;
            }
        }

        return RemainingWordsConnected(slots, grid, skip);
    }

    private static bool WouldLeaveOrphanAdjacency(WordSlot slot, GridState grid, ReadOnlySpan<int> skip)
    {
        for (var index = 0; index < slot.Answer.Length - 1; index++)
        {
            var first = CellAt(slot.Row, slot.Column, slot.Direction, index);
            var second = CellAt(slot.Row, slot.Column, slot.Direction, index + 1);
            if (CellOccupiedByRemaining(grid, first.Row, first.Column, skip)
                && CellOccupiedByRemaining(grid, second.Row, second.Column, skip))
            {
                return true;
            }
        }

        return false;
    }

    private static bool CellOccupiedByRemaining(GridState grid, int row, int column, ReadOnlySpan<int> skip)
    {
        var across = grid.WordAt(row, column, CrosswordDirection.Across);
        if (across >= 0 && !ContainsIndex(skip, across))
        {
            return true;
        }

        var down = grid.WordAt(row, column, CrosswordDirection.Down);
        return down >= 0 && !ContainsIndex(skip, down);
    }

    private static bool RemainingWordsConnected(List<WordSlot> slots, GridState grid, ReadOnlySpan<int> skip)
    {
        var remaining = 0;
        var start = -1;
        for (var index = 0; index < slots.Count; index++)
        {
            if (!slots[index].Placed || ContainsIndex(skip, index))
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
            EnqueueNeighbors(slots[index], grid, skip, visited, queue, ref tail);
        }

        return seen == remaining;
    }

    private static void EnqueueNeighbors(
        WordSlot slot,
        GridState grid,
        ReadOnlySpan<int> skip,
        Span<bool> visited,
        Span<int> queue,
        ref int tail)
    {
        for (var index = 0; index < slot.Answer.Length; index++)
        {
            var (row, column) = CellAt(slot.Row, slot.Column, slot.Direction, index);
            var other = grid.PerpendicularWordAt(row, column, slot.Direction);
            if (other < 0 || ContainsIndex(skip, other) || visited[other])
            {
                continue;
            }

            visited[other] = true;
            queue[tail++] = other;
        }
    }

    private static bool ContainsIndex(ReadOnlySpan<int> skip, int index)
    {
        for (var item = 0; item < skip.Length; item++)
        {
            if (skip[item] == index)
            {
                return true;
            }
        }

        return false;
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

    private static bool SameLayout(List<WordSlot> slots, SlotPlacement[] original)
    {
        for (var index = 0; index < slots.Count; index++)
        {
            var slot = slots[index];
            var previous = original[index];
            if (slot.Placed != previous.Placed)
            {
                return false;
            }

            if (!slot.Placed)
            {
                continue;
            }

            if (slot.Row != previous.Row
                || slot.Column != previous.Column
                || slot.Direction != previous.Direction)
            {
                return false;
            }
        }

        return true;
    }

    private static SearchMove ClassifyMove(in LayoutStats chosen, in LayoutStats original, bool sameGeometry)
    {
        if (IsBetterCore(chosen, original))
        {
            return SearchMove.Better;
        }

        if (sameGeometry)
        {
            return SearchMove.Failed;
        }

        if (chosen.Placed == original.Placed
            && chosen.Crossings == original.Crossings
            && chosen.Area <= original.Area)
        {
            return SearchMove.Sideways;
        }

        return SearchMove.Failed;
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
