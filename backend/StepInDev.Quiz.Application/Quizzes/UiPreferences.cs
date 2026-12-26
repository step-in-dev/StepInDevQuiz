namespace StepInDev.Quiz.Application.Quizzes;

public sealed record UiPreferences(
    double TreePaneWidth,
    int Port = 38471,
    bool StartWebServerOnLaunch = true,
    double? WindowX = null,
    double? WindowY = null,
    double? WindowWidth = null,
    double? WindowHeight = null,
    bool WindowMaximized = false,
    double AttemptsNameColumnWidth = 200,
    IReadOnlyList<Guid>? QuizCollapsedFolderIds = null,
    IReadOnlyList<Guid>? CrosswordCollapsedFolderIds = null,
    LibrarySortOrder QuizSortOrder = LibrarySortOrder.Title,
    LibrarySortOrder CrosswordSortOrder = LibrarySortOrder.Title,
    IReadOnlyList<Guid>? TypingCollapsedFolderIds = null,
    LibrarySortOrder TypingSortOrder = LibrarySortOrder.Title)
{
    private static readonly IReadOnlyList<Guid> NoCollapsedFolders = [];

    public const double DefaultTreePaneWidth = 280;

    public const double MinTreePaneWidth = 200;

    public const double MaxTreePaneWidth = 700;

    public const double DefaultAttemptsNameColumnWidth = 200;

    public const double MinAttemptsNameColumnWidth = 100;

    public const double MaxAttemptsNameColumnWidth = 480;

    public const int DefaultPort = 38471;

    public const int MinPort = 1;

    public const int MaxPort = 65535;

    public const bool DefaultStartWebServerOnLaunch = true;

    public const double MinWindowWidth = 900;

    public const double MinWindowHeight = 500;

    public const double MaxWindowWidth = 10000;

    public const double MaxWindowHeight = 10000;

    public static UiPreferences Empty { get; } = new(
        DefaultTreePaneWidth,
        DefaultPort,
        DefaultStartWebServerOnLaunch,
        QuizCollapsedFolderIds: NoCollapsedFolders,
        CrosswordCollapsedFolderIds: NoCollapsedFolders,
        TypingCollapsedFolderIds: NoCollapsedFolders);

    public UiPreferences Normalized()
    {
        var width = TreePaneWidth;
        if (double.IsNaN(width) || double.IsInfinity(width) || width <= 0)
        {
            width = DefaultTreePaneWidth;
        }

        var nameWidth = AttemptsNameColumnWidth;
        if (double.IsNaN(nameWidth) || double.IsInfinity(nameWidth) || nameWidth <= 0)
        {
            nameWidth = DefaultAttemptsNameColumnWidth;
        }

        var port = Port is < MinPort or > MaxPort ? DefaultPort : Port;

        return new UiPreferences(
            Math.Clamp(width, MinTreePaneWidth, MaxTreePaneWidth),
            port,
            StartWebServerOnLaunch,
            NormalizeCoordinate(WindowX),
            NormalizeCoordinate(WindowY),
            NormalizeSize(WindowWidth, MinWindowWidth, MaxWindowWidth),
            NormalizeSize(WindowHeight, MinWindowHeight, MaxWindowHeight),
            WindowMaximized,
            Math.Clamp(nameWidth, MinAttemptsNameColumnWidth, MaxAttemptsNameColumnWidth),
            NormalizeFolderIds(QuizCollapsedFolderIds),
            NormalizeFolderIds(CrosswordCollapsedFolderIds),
            Enum.IsDefined(QuizSortOrder) ? QuizSortOrder : LibrarySortOrder.Title,
            CrosswordSortOrder is LibrarySortOrder.UpdatedNewest
                ? LibrarySortOrder.UpdatedNewest
                : LibrarySortOrder.Title,
            NormalizeFolderIds(TypingCollapsedFolderIds),
            TypingSortOrder is LibrarySortOrder.Title
                or LibrarySortOrder.UpdatedNewest
                or LibrarySortOrder.LastAttemptNewest
                ? TypingSortOrder
                : LibrarySortOrder.Title);
    }

    public bool Equals(UiPreferences? other)
    {
        if (other is null)
        {
            return false;
        }

        return EqualityComparer<double>.Default.Equals(TreePaneWidth, other.TreePaneWidth)
            && Port == other.Port
            && StartWebServerOnLaunch == other.StartWebServerOnLaunch
            && Nullable.Equals(WindowX, other.WindowX)
            && Nullable.Equals(WindowY, other.WindowY)
            && Nullable.Equals(WindowWidth, other.WindowWidth)
            && Nullable.Equals(WindowHeight, other.WindowHeight)
            && WindowMaximized == other.WindowMaximized
            && EqualityComparer<double>.Default.Equals(AttemptsNameColumnWidth, other.AttemptsNameColumnWidth)
            && FolderIdsEqual(QuizCollapsedFolderIds, other.QuizCollapsedFolderIds)
            && FolderIdsEqual(CrosswordCollapsedFolderIds, other.CrosswordCollapsedFolderIds)
            && FolderIdsEqual(TypingCollapsedFolderIds, other.TypingCollapsedFolderIds)
            && QuizSortOrder == other.QuizSortOrder
            && CrosswordSortOrder == other.CrosswordSortOrder
            && TypingSortOrder == other.TypingSortOrder;
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(TreePaneWidth);
        hash.Add(Port);
        hash.Add(StartWebServerOnLaunch);
        hash.Add(WindowX);
        hash.Add(WindowY);
        hash.Add(WindowWidth);
        hash.Add(WindowHeight);
        hash.Add(WindowMaximized);
        hash.Add(AttemptsNameColumnWidth);
        AddFolderIds(ref hash, QuizCollapsedFolderIds);
        AddFolderIds(ref hash, CrosswordCollapsedFolderIds);
        AddFolderIds(ref hash, TypingCollapsedFolderIds);
        hash.Add(QuizSortOrder);
        hash.Add(CrosswordSortOrder);
        hash.Add(TypingSortOrder);
        return hash.ToHashCode();
    }

    private static double? NormalizeCoordinate(double? value)
    {
        if (value is null)
        {
            return null;
        }

        var number = value.Value;
        if (double.IsNaN(number) || double.IsInfinity(number))
        {
            return null;
        }

        return number;
    }

    private static double? NormalizeSize(double? value, double min, double max)
    {
        if (value is null)
        {
            return null;
        }

        var number = value.Value;
        if (double.IsNaN(number) || double.IsInfinity(number) || number <= 0)
        {
            return null;
        }

        return Math.Clamp(number, min, max);
    }

    private static IReadOnlyList<Guid> NormalizeFolderIds(IReadOnlyList<Guid>? ids)
    {
        if (ids is null || ids.Count == 0)
        {
            return NoCollapsedFolders;
        }

        var normalized = ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        return normalized.Length == 0 ? NoCollapsedFolders : normalized;
    }

    private static bool FolderIdsEqual(IReadOnlyList<Guid>? left, IReadOnlyList<Guid>? right)
    {
        var leftCount = left?.Count ?? 0;
        var rightCount = right?.Count ?? 0;
        if (leftCount != rightCount)
        {
            return false;
        }

        for (var i = 0; i < leftCount; i++)
        {
            if (left![i] != right![i])
            {
                return false;
            }
        }

        return true;
    }

    private static void AddFolderIds(ref HashCode hash, IReadOnlyList<Guid>? ids)
    {
        if (ids is null)
        {
            return;
        }

        foreach (var id in ids)
        {
            hash.Add(id);
        }
    }
}
