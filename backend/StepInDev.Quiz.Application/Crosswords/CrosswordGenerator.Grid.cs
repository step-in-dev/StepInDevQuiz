using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public static partial class CrosswordGenerator
{
    private sealed class LetterTable
    {
        private readonly char[] _sorted;

        private LetterTable(char[] sorted) => _sorted = sorted;

        public int Count => _sorted.Length;

        public static LetterTable FromSlots(List<WordSlot> slots) =>
            new(slots.SelectMany(slot => slot.Answer).Distinct().Order().ToArray());

        public int IdOf(char letter) => Array.BinarySearch(_sorted, letter);
    }

    private sealed class Snapshot
    {
        public Snapshot(int wordCount, LetterTable letters)
        {
            Grid = new GridState(letters);
            Slots = new SlotPlacement[wordCount];
        }

        public GridState Grid { get; }

        public SlotPlacement[] Slots { get; }

        public void Save(List<WordSlot> slots, GridState grid)
        {
            Grid.CopyFrom(grid);
            for (var index = 0; index < slots.Count; index++)
            {
                var slot = slots[index];
                Slots[index] = new SlotPlacement(slot.Row, slot.Column, slot.Direction, slot.Placed);
            }
        }

        public void Restore(List<WordSlot> slots, GridState grid)
        {
            grid.CopyFrom(Grid);
            for (var index = 0; index < slots.Count; index++)
            {
                slots[index].Restore(Slots[index]);
            }
        }
    }

    private sealed class SearchWorkspace
    {
        public SearchWorkspace(int wordCount, LetterTable letters)
        {
            Letters = letters;
            Original = new Snapshot(wordCount, letters);
            PostRemove = new Snapshot(wordCount, letters);
            SavedA = new Snapshot(wordCount, letters);
            Scratch = new Snapshot(wordCount, letters);
            ReinsertBest = new Snapshot(wordCount, letters);
            BestEver = new Snapshot(wordCount, letters);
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
        public Snapshot Original { get; }
        public Snapshot PostRemove { get; }
        public Snapshot SavedA { get; }
        public Snapshot Scratch { get; }
        public Snapshot ReinsertBest { get; }
        public Snapshot BestEver { get; }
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
                    _occupiedCount--;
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
