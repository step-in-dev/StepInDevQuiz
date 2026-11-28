namespace StepInDev.Quiz.Domain.Crosswords;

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
    private CrosswordLayout(
        int rows,
        int columns,
        IReadOnlyList<char?> cells,
        IReadOnlyList<CrosswordPlacement> across,
        IReadOnlyList<CrosswordPlacement> down,
        IReadOnlyList<string> entryOrder)
    {
        Rows = rows;
        Columns = columns;
        Cells = cells;
        Across = across;
        Down = down;
        Placements = [.. across, .. down];
        EntryOrder = entryOrder;
    }

    public int Rows { get; }

    public int Columns { get; }

    public IReadOnlyList<char?> Cells { get; }

    public IReadOnlyList<CrosswordPlacement> Across { get; }

    public IReadOnlyList<CrosswordPlacement> Down { get; }

    public IReadOnlyList<CrosswordPlacement> Placements { get; }

    public IReadOnlyList<string> EntryOrder { get; }

    public int PlacedCount => Across.Count + Down.Count;

    public bool HasSameAnswers(IReadOnlyList<CrosswordEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count != PlacedCount)
        {
            return false;
        }

        var remaining = new HashSet<string>(Placements.Select(placement => placement.Answer), StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            var answer = CrosswordText.NormalizeAnswer(entry.Answer ?? string.Empty);
            if (!remaining.Remove(answer))
            {
                return false;
            }
        }

        return remaining.Count == 0;
    }

    public bool ContainsAnswers(IReadOnlyList<CrosswordEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var answers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            answers.Add(CrosswordText.NormalizeAnswer(entry.Answer ?? string.Empty));
        }

        return Placements.All(placement => answers.Contains(placement.Answer));
    }

    public CrosswordLayout WithClues(IReadOnlyList<CrosswordEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (!HasSameAnswers(entries))
        {
            throw new InvalidCrosswordException("Список слов не совпадает с сеткой.");
        }

        var clues = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            var answer = CrosswordText.NormalizeAnswer(entry.Answer ?? string.Empty);
            clues[answer] = CrosswordText.NormalizeClue(entry.Clue ?? string.Empty);
        }

        var placements = Placements
            .Select(placement => placement with { Clue = clues[placement.Answer] })
            .ToList();
        return FromPlacements(
            Rows,
            Columns,
            placements,
            entries.Select(entry => CrosswordText.NormalizeAnswer(entry.Answer ?? string.Empty)).ToList());
    }

    public char? GetCell(int row, int column)
    {
        if (row < 0 || row >= Rows || column < 0 || column >= Columns)
        {
            throw new ArgumentOutOfRangeException(nameof(row));
        }

        return Cells[(row * Columns) + column];
    }

    public static CrosswordLayout FromPlacements(
        int rows,
        int columns,
        IReadOnlyList<CrosswordPlacement> placements,
        IReadOnlyList<string>? entryOrder = null)
    {
        ArgumentNullException.ThrowIfNull(placements);

        if (rows == 0 && columns == 0)
        {
            if (placements.Count > 0)
            {
                throw new InvalidCrosswordException("Слово выходит за пределы сетки.");
            }

            return new CrosswordLayout(0, 0, [], [], [], []);
        }

        if (rows is < 1 or > CrosswordLimits.MaxGridSize
            || columns is < 1 or > CrosswordLimits.MaxGridSize)
        {
            throw new InvalidCrosswordException(
                $"Размер сетки — от 1 до {CrosswordLimits.MaxGridSize}.");
        }

        if (placements.Count > CrosswordLimits.MaxWords)
        {
            throw new InvalidCrosswordException(
                $"Слишком много слов — максимум {CrosswordLimits.MaxWords}.");
        }

        if (placements.Count == 0)
        {
            throw new InvalidCrosswordException("Нужно хотя бы одно слово.");
        }

        var cells = new char?[rows * columns];
        var normalized = new List<CrosswordPlacement>(placements.Count);
        var seenAnswers = new HashSet<string>(StringComparer.Ordinal);
        var numbersByStart = new Dictionary<(int Row, int Column), int>();
        var startsByNumber = new Dictionary<int, (int Row, int Column)>();

        foreach (var placement in placements)
        {
            if (!Enum.IsDefined(placement.Direction))
            {
                throw new InvalidCrosswordException("Неизвестное направление слова.");
            }

            if (placement.Number < 1)
            {
                throw new InvalidCrosswordException("Номер слова должен быть больше нуля.");
            }

            var answer = CrosswordText.NormalizeAnswer(placement.Answer ?? string.Empty);
            var clue = CrosswordText.NormalizeClue(placement.Clue ?? string.Empty);
            ValidateAnswer(answer);
            ValidateClue(answer, clue);

            if (!seenAnswers.Add(answer))
            {
                throw new InvalidCrosswordException($"Слово «{answer}» уже указано.");
            }

            EnsureWordFits(rows, columns, placement.Row, placement.Column, placement.Direction, answer);
            PlaceWord(cells, columns, placement.Row, placement.Column, placement.Direction, answer);

            var start = (placement.Row, placement.Column);
            if (numbersByStart.TryGetValue(start, out var existingNumber) && existingNumber != placement.Number)
            {
                throw new InvalidCrosswordException("У одной начальной клетки несколько номеров.");
            }

            numbersByStart[start] = placement.Number;
            if (startsByNumber.TryGetValue(placement.Number, out var existingStart)
                && existingStart != start)
            {
                throw new InvalidCrosswordException($"Номер {placement.Number} используется в разных клетках.");
            }

            startsByNumber[placement.Number] = start;
            normalized.Add(placement with { Answer = answer, Clue = clue });
        }

        foreach (var placement in normalized)
        {
            EnsureWordBounded(cells, rows, columns, placement);
        }

        var across = normalized
            .Where(placement => placement.Direction == CrosswordDirection.Across)
            .OrderBy(placement => placement.Number)
            .ThenBy(placement => placement.Row)
            .ThenBy(placement => placement.Column)
            .ToList();
        var down = normalized
            .Where(placement => placement.Direction == CrosswordDirection.Down)
            .OrderBy(placement => placement.Number)
            .ThenBy(placement => placement.Row)
            .ThenBy(placement => placement.Column)
            .ToList();

        IReadOnlyList<CrosswordPlacement> acrossThenDown = [.. across, .. down];
        return new CrosswordLayout(
            rows,
            columns,
            cells,
            across,
            down,
            NormalizeEntryOrder(acrossThenDown, entryOrder));
    }

    private static List<string> NormalizeEntryOrder(
        IReadOnlyList<CrosswordPlacement> acrossThenDown,
        IReadOnlyList<string>? entryOrder)
    {
        var remaining = new HashSet<string>(
            acrossThenDown.Select(placement => placement.Answer),
            StringComparer.Ordinal);
        var order = new List<string>(remaining.Count);
        if (entryOrder is not null)
        {
            foreach (var raw in entryOrder)
            {
                if (string.IsNullOrEmpty(raw))
                {
                    continue;
                }

                var answer = CrosswordText.NormalizeAnswer(raw);
                if (answer.Length == 0 || !remaining.Remove(answer))
                {
                    continue;
                }

                order.Add(answer);
            }
        }

        order.AddRange(
            acrossThenDown
                .Select(placement => placement.Answer)
                .Where(remaining.Contains));
        return order;
    }

    private static void ValidateAnswer(string answer)
    {
        if (answer.Length == 0)
        {
            throw new InvalidCrosswordException("Пустое слово.");
        }

        if (answer.Contains(' ', StringComparison.Ordinal))
        {
            throw new InvalidCrosswordException($"Слово «{answer}» должно быть одним словом без пробелов.");
        }

        if (!answer.All(CrosswordText.IsAllowedAnswerChar))
        {
            throw new InvalidCrosswordException(
                $"Слово «{answer}» может содержать только буквы, цифры и дефис.");
        }

        if (answer.Length < CrosswordLimits.MinWordLength)
        {
            throw new InvalidCrosswordException(
                $"Слово «{answer}» слишком короткое — минимум {CrosswordLimits.MinWordLength} буквы.");
        }

        if (answer.Length > CrosswordLimits.MaxWordLength)
        {
            throw new InvalidCrosswordException(
                $"Слово «{answer}» слишком длинное — максимум {CrosswordLimits.MaxWordLength} букв.");
        }
    }

    private static void ValidateClue(string answer, string clue)
    {
        if (clue.Length == 0)
        {
            throw new InvalidCrosswordException($"У слова «{answer}» пустое описание.");
        }

        if (clue.Length > CrosswordLimits.MaxClueLength)
        {
            throw new InvalidCrosswordException(
                $"У слова «{answer}» описание слишком длинное — максимум {CrosswordLimits.MaxClueLength} символов.");
        }
    }

    private static void EnsureWordFits(
        int rows,
        int columns,
        int row,
        int column,
        CrosswordDirection direction,
        string answer)
    {
        var last = CellAt(row, column, direction, answer.Length - 1);
        if (!InBounds(row, column, rows, columns) || !InBounds(last.Row, last.Column, rows, columns))
        {
            throw new InvalidCrosswordException($"Слово «{answer}» выходит за пределы сетки.");
        }
    }

    private static void PlaceWord(
        char?[] cells,
        int columns,
        int row,
        int column,
        CrosswordDirection direction,
        string answer)
    {
        for (var index = 0; index < answer.Length; index++)
        {
            var cell = CellAt(row, column, direction, index);
            var offset = (cell.Row * columns) + cell.Column;
            var existing = cells[offset];
            if (existing is char letter && letter != answer[index])
            {
                throw new InvalidCrosswordException(
                    $"На пересечении не совпадают буквы (строка {cell.Row + 1}, столбец {cell.Column + 1}).");
            }

            cells[offset] = answer[index];
        }
    }

    private static void EnsureWordBounded(
        char?[] cells,
        int rows,
        int columns,
        CrosswordPlacement placement)
    {
        var before = CellAt(placement.Row, placement.Column, placement.Direction, -1);
        if (HasLetter(cells, rows, columns, before.Row, before.Column))
        {
            throw new InvalidCrosswordException($"Слово «{placement.Answer}» начинается не с начала.");
        }

        var after = CellAt(placement.Row, placement.Column, placement.Direction, placement.Answer.Length);
        if (HasLetter(cells, rows, columns, after.Row, after.Column))
        {
            throw new InvalidCrosswordException($"Слово «{placement.Answer}» не заканчивается на границе.");
        }
    }

    private static bool HasLetter(char?[] cells, int rows, int columns, int row, int column) =>
        InBounds(row, column, rows, columns) && cells[(row * columns) + column] is not null;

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
}
