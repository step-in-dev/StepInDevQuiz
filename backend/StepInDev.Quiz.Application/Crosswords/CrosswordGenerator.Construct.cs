using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public static partial class CrosswordGenerator
{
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

    private static void CollectUnplacedMoves(
        List<WordSlot> slots,
        GridState grid,
        List<Candidate> moves,
        ReadOnlySpan<int> skip = default)
    {
        for (var index = 0; index < slots.Count; index++)
        {
            if (!slots[index].Placed && !ContainsIndex(skip, index))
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

    private static int HardestUnplacedWithMoves(
        List<WordSlot> slots,
        GridState grid,
        SearchWorkspace workspace,
        ReadOnlySpan<int> skip)
    {
        workspace.Moves.Clear();
        CollectUnplacedMoves(slots, grid, workspace.Moves, skip);
        return workspace.Moves.Count == 0 ? -1 : HardestSlotWithMoves(workspace.Moves, slots, workspace);
    }

    private static int HardestSlotWithMoves(List<Candidate> moves, List<WordSlot> slots, SearchWorkspace workspace)
    {
        var counts = workspace.SlotCounts;
        Array.Clear(counts);
        for (var index = 0; index < moves.Count; index++)
        {
            counts[moves[index].SlotIndex] = 1;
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

    private static void TryPlaceUnplaced(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace,
        ReadOnlySpan<int> skip = default)
    {
        var moves = workspace.Moves;
        while (true)
        {
            moves.Clear();
            CollectUnplacedMoves(slots, grid, moves, skip);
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
        ReadOnlySpan<int> skip = default)
    {
        var moves = workspace.Moves;
        var subset = workspace.ExtraMoves;
        while (true)
        {
            moves.Clear();
            CollectUnplacedMoves(slots, grid, moves, skip);
            if (moves.Count == 0)
            {
                return;
            }

            var chosenSlot = HardestSlotWithMoves(moves, slots, workspace);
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

    private static void ShufflePrefix(int[] values, int count, Random random)
    {
        for (var index = count - 1; index > 0; index--)
        {
            var swapIndex = random.Next(index + 1);
            (values[index], values[swapIndex]) = (values[swapIndex], values[index]);
        }
    }
}
