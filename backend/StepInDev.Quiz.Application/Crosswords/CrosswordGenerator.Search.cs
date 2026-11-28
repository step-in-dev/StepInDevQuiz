using System.Text;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public static partial class CrosswordGenerator
{
    private static void ConsiderForPool(List<LayoutPoolItem> pool, List<WordSlot> slots, GridState grid)
    {
        var stats = ReadStats(slots, grid);
        var worstIndex = 0;
        if (pool.Count == TopLayoutPoolSize)
        {
            for (var index = 1; index < pool.Count; index++)
            {
                if (pool[worstIndex].Stats.IsBetterThan(pool[index].Stats))
                {
                    worstIndex = index;
                }
            }

            if (!stats.IsBetterThan(pool[worstIndex].Stats))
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

            if (stats.IsBetterThan(pool[index].Stats))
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
            Stats = stats,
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
        item.Stats = stats;
        item.Signature = signature;
    }

    private static LayoutStats ReadStats(List<WordSlot> slots, GridState grid)
    {
        var (rows, columns) = grid.Size();
        return new LayoutStats(CountPlaced(slots), grid.Crossings, rows * columns, Math.Abs(rows - columns));
    }

    private static void RefreshStats(LayoutPoolItem item)
    {
        var stats = ReadStats(item.Slots, item.Grid);
        item.Stats = stats;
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
            if (index == 0 || pool[index].Stats.IsBetterThan(best.Stats))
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
        workspace.BestEver.Save(slots, grid);
        workspace.BestStats = stats;
    }

    private static bool ConsiderBest(List<WordSlot> slots, GridState grid, SearchWorkspace workspace)
    {
        var stats = ReadStats(slots, grid);
        if (!stats.IsBetterThan(workspace.BestStats))
        {
            return false;
        }

        CaptureBest(slots, grid, workspace, stats);
        return true;
    }

    private static void RestoreBest(List<WordSlot> slots, GridState grid, SearchWorkspace workspace)
    {
        workspace.BestEver.Restore(slots, grid);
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
                if (!slot.Placed || !CanSafelyRemove(slots, grid, slot.Index))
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
            if (ReadStats(slots, grid).IsBetterIgnoringSquareness(before))
            {
                return true;
            }

            RemoveWord(slot, grid, slots);
            PlaceWord(slot, oldRow, oldColumn, oldDirection, grid);
            return false;
        }

        workspace.Scratch.Save(slots, grid);
        var topCount = CollectTopGreedy(workspace.Moves, workspace.TopMoves, RelocateTopK);
        var found = false;
        var bestStats = before;
        for (var index = 0; index < topCount; index++)
        {
            workspace.Scratch.Restore(slots, grid);
            PlaceWord(slot, workspace.TopMoves[index], grid);
            TryPlaceUnplaced(slots, grid, random, workspace);
            var stats = ReadStats(slots, grid);
            if (!stats.IsBetterIgnoringSquareness(bestStats))
            {
                continue;
            }

            found = true;
            bestStats = stats;
            workspace.ReinsertBest.Save(slots, grid);
            if (stats.Placed > before.Placed)
            {
                break;
            }
        }

        if (found)
        {
            workspace.ReinsertBest.Restore(slots, grid);
            return true;
        }

        workspace.Scratch.Restore(slots, grid);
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
        workspace.Original.Save(slots, grid);
        RemoveWord(slots[first], grid, slots);
        RemoveWord(slots[second], grid, slots);
        workspace.PostRemove.Save(slots, grid);

        var statsA = ReinsertPair(slots, grid, random, workspace, indexA: first, indexB: second);
        workspace.SavedA.Save(slots, grid);

        workspace.PostRemove.Restore(slots, grid);
        var statsB = ReinsertPair(slots, grid, random, workspace, indexA: second, indexB: first);

        var preferA = statsA.IsBetterThan(statsB);
        var chosen = preferA ? statsA : statsB;
        if (preferA)
        {
            workspace.SavedA.Restore(slots, grid);
        }

        var move = ClassifyMove(chosen, original, SameLayout(slots, workspace.Original.Slots));
        if (move == SearchMove.Failed)
        {
            workspace.Original.Restore(slots, grid);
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
        workspace.Scratch.Save(slots, grid);

        var haveBest = false;
        var bestIsNoOp = false;
        var bestStats = default(LayoutStats);
        if (CountPlaced(slots) < slots.Count - 2)
        {
            TryPlaceUnplaced(slots, grid, random, workspace, [indexA, indexB]);
            TryPlaceSlot(slots[indexA], grid, random, workspace);
            TryPlaceSlot(slots[indexB], grid, random, workspace);
            TryPlaceUnplaced(slots, grid, random, workspace);
            ConsiderReinsert(slots, grid, workspace, ref haveBest, ref bestIsNoOp, ref bestStats);
            workspace.Scratch.Restore(slots, grid);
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
            workspace.ReinsertBest.Restore(slots, grid);
            return bestStats;
        }

        var topCount = CollectTopGreedy(workspace.Moves, workspace.TopMoves, RipUpFirstWordCandidates);
        var extraCount = CollectBridgeExtras(slots, grid, workspace, indexA, indexB, topCount);
        var candidateCount = topCount + extraCount;
        for (var index = 0; index < candidateCount; index++)
        {
            workspace.Scratch.Restore(slots, grid);
            PlaceWord(slots[indexA], workspace.TopMoves[index], grid);
            TryPlaceSlot(slots[indexB], grid, random, workspace);
            TryPlaceUnplaced(slots, grid, random, workspace);
            ConsiderReinsert(slots, grid, workspace, ref haveBest, ref bestIsNoOp, ref bestStats);
        }

        workspace.ReinsertBest.Restore(slots, grid);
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
        var noOp = SameLayout(slots, workspace.Original.Slots);
        if (noOp)
        {
            if (haveBest)
            {
                return;
            }

            haveBest = true;
            bestIsNoOp = true;
            bestStats = stats;
            workspace.ReinsertBest.Save(slots, grid);
            return;
        }

        if (haveBest
            && !stats.IsBetterThan(bestStats)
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
        workspace.ReinsertBest.Save(slots, grid);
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
        workspace.Original.Save(slots, grid);
        for (var index = 0; index < clusterSize; index++)
        {
            RemoveWord(slots[workspace.Cluster[index]], grid, slots);
        }

        workspace.PostRemove.Save(slots, grid);

        var haveBest = false;
        var bestStats = original;
        for (var variant = 0; variant < 3; variant++)
        {
            workspace.PostRemove.Restore(slots, grid);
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
                TryPlaceUnplacedHardest(slots, grid, random, workspace);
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
            if (haveBest && !stats.IsBetterThan(bestStats))
            {
                continue;
            }

            haveBest = true;
            bestStats = stats;
            workspace.ReinsertBest.Save(slots, grid);
        }

        if (!haveBest)
        {
            workspace.Original.Restore(slots, grid);
            return SearchMove.Failed;
        }

        workspace.ReinsertBest.Restore(slots, grid);
        var move = ClassifyMove(bestStats, original, SameLayout(slots, workspace.Original.Slots));
        if (move == SearchMove.Failed)
        {
            workspace.Original.Restore(slots, grid);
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
        SortIndicesByCrossings(slots, grid, neighbors[..neighborCount]);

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

    private static void SortIndicesByCrossings(List<WordSlot> slots, GridState grid, Span<int> indices)
    {
        var count = indices.Length;
        Span<int> crossings = stackalloc int[count];
        for (var index = 0; index < count; index++)
        {
            crossings[index] = CountWordCrossings(slots[indices[index]], grid);
        }

        for (var index = 1; index < count; index++)
        {
            var slotIndex = indices[index];
            var crossing = crossings[index];
            var insert = index;
            while (insert > 0 && crossings[insert - 1] > crossing)
            {
                indices[insert] = indices[insert - 1];
                crossings[insert] = crossings[insert - 1];
                insert--;
            }

            indices[insert] = slotIndex;
            crossings[insert] = crossing;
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
        workspace.Original.Save(slots, grid);
        var found = false;
        var bestStats = original;
        for (var sample = 0; sample < 4; sample++)
        {
            workspace.Original.Restore(slots, grid);
            if (!TryPickKickWords(slots, grid, random, workspace, out var kickCount))
            {
                break;
            }

            for (var index = 0; index < kickCount; index++)
            {
                RemoveWord(slots[workspace.Kick[index]], grid, slots);
            }

            workspace.PostRemove.Save(slots, grid);

            var kickA = workspace.Kick[0];
            var kickB = kickCount > 1 ? workspace.Kick[1] : -1;
            var hardest = HardestUnplacedWithMoves(slots, grid, workspace, [kickA, kickB]);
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
                workspace.PostRemove.Restore(slots, grid);
                if (hardest >= 0 && topCount > 0)
                {
                    PlaceWord(slots[hardest], workspace.TopMoves[index], grid);
                }

                TryPlaceUnplacedHardest(slots, grid, random, workspace, [kickA, kickB]);
                TryPlaceUnplaced(slots, grid, random, workspace);
                var stats = ReadStats(slots, grid);
                if (!stats.IsBetterIgnoringSquareness(bestStats))
                {
                    continue;
                }

                found = true;
                bestStats = stats;
                workspace.ReinsertBest.Save(slots, grid);
                if (stats.Placed > original.Placed)
                {
                    workspace.ReinsertBest.Restore(slots, grid);
                    return true;
                }
            }
        }

        if (!found)
        {
            workspace.Original.Restore(slots, grid);
            return false;
        }

        workspace.ReinsertBest.Restore(slots, grid);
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
                if (!CanSafelyRemove(slots, grid, first))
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
            if (first >= 0 && CanSafelyRemove(slots, grid, first))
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
        int exceptIndex) =>
        PickWeighted(
            slots,
            exceptIndex,
            index => KickWeight(slots[index], grid, workspace.Rarity[index]),
            random);

    private static int PickWeighted(List<WordSlot> slots, int exceptIndex, Func<int, int> weight, Random random)
    {
        var total = 0;
        for (var index = 0; index < slots.Count; index++)
        {
            if (slots[index].Placed && index != exceptIndex)
            {
                total += weight(index);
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

            cumulative += weight(index);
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

    private static int FillPlacedOrder(List<WordSlot> slots, GridState grid, int[] order, Random random)
    {
        var count = FillShuffledPlaced(slots, order, random);
        SortIndicesByCrossings(slots, grid, order.AsSpan(0, count));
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

    private static int PickLowCrossingWord(List<WordSlot> slots, GridState grid, Random random, int exceptIndex) =>
        PickWeighted(
            slots,
            exceptIndex,
            index => LowCrossingWeight(CountWordCrossings(slots[index], grid)),
            random);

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

    private static bool CanSafelyRemove(List<WordSlot> slots, GridState grid, params ReadOnlySpan<int> skip)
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
        if (chosen.IsBetterIgnoringSquareness(original))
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
}
