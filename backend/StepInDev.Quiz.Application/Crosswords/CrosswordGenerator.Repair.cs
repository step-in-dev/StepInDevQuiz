namespace StepInDev.Quiz.Application.Crosswords;

public static partial class CrosswordGenerator
{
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
        var best = new RepairBest(original);
        for (var sample = 0; sample < 4; sample++)
        {
            workspace.Original.Restore(slots, grid);
            if (!TryPickKickWords(slots, grid, random, workspace, out var kickCount))
            {
                break;
            }

            RemoveKickWords(slots, grid, workspace, kickCount);
            if (TryReinsertAfterKick(slots, grid, random, workspace, kickCount, original.Placed, ref best))
            {
                workspace.ReinsertBest.Restore(slots, grid);
                return true;
            }
        }

        if (!best.Found)
        {
            workspace.Original.Restore(slots, grid);
            return false;
        }

        workspace.ReinsertBest.Restore(slots, grid);
        return true;
    }

    private static void RemoveKickWords(
        List<WordSlot> slots,
        GridState grid,
        SearchWorkspace workspace,
        int kickCount)
    {
        for (var index = 0; index < kickCount; index++)
        {
            RemoveWord(slots[workspace.Kick[index]], grid, slots);
        }

        workspace.PostRemove.Save(slots, grid);
    }

    private static bool TryReinsertAfterKick(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace,
        int kickCount,
        int originalPlaced,
        ref RepairBest best)
    {
        var kickA = workspace.Kick[0];
        var kickB = kickCount > 1 ? workspace.Kick[1] : -1;
        var hardest = HardestUnplacedWithMoves(slots, grid, workspace, [kickA, kickB]);
        var topCount = CollectHardestTopMoves(slots, grid, workspace, hardest);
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
            if (!stats.IsBetterIgnoringSquareness(best.Stats))
            {
                continue;
            }

            best.Found = true;
            best.Stats = stats;
            workspace.ReinsertBest.Save(slots, grid);
            if (stats.Placed > originalPlaced)
            {
                return true;
            }
        }

        return false;
    }

    private static int CollectHardestTopMoves(
        List<WordSlot> slots,
        GridState grid,
        SearchWorkspace workspace,
        int hardest)
    {
        if (hardest < 0)
        {
            return 0;
        }

        workspace.Moves.Clear();
        FindCandidates(slots[hardest], grid, workspace.Moves);
        return CollectTopGreedy(workspace.Moves, workspace.TopMoves, RepairTopMoves);
    }

    private static bool TryPickKickWords(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace,
        out int kickCount)
    {
        var placed = CountPlaced(slots);
        kickCount = placed >= 4 && (HasLongUnplacedWord(slots) || random.Next(2) == 0) ? 2 : 1;
        if (TrySampleKickWords(slots, grid, random, workspace, kickCount))
        {
            return true;
        }

        if (kickCount != 2)
        {
            return false;
        }

        kickCount = 1;
        return TryPickSingleKick(slots, grid, random, workspace);
    }

    private static bool HasLongUnplacedWord(List<WordSlot> slots)
    {
        for (var index = 0; index < slots.Count; index++)
        {
            if (!slots[index].Placed && slots[index].Answer.Length >= 10)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TrySampleKickWords(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace,
        int kickCount)
    {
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

            if (TryPickSecondKick(slots, grid, random, workspace, first))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryPickSecondKick(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace,
        int first)
    {
        var second = PickKickWord(slots, grid, random, workspace, exceptIndex: first);
        if (second < 0 || second == first || !CanSafelyRemove(slots, grid, first, second))
        {
            return false;
        }

        workspace.Kick[0] = first;
        workspace.Kick[1] = second;
        return true;
    }

    private static bool TryPickSingleKick(
        List<WordSlot> slots,
        GridState grid,
        Random random,
        SearchWorkspace workspace)
    {
        var first = PickKickWord(slots, grid, random, workspace, exceptIndex: -1);
        if (first < 0 || !CanSafelyRemove(slots, grid, first))
        {
            return false;
        }

        workspace.Kick[0] = first;
        return true;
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

    private struct RepairBest(LayoutStats stats)
    {
        public LayoutStats Stats = stats;
        public bool Found;
    }
}
