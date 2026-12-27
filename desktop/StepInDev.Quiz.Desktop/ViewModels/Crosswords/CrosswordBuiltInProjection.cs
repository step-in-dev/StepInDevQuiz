using StepInDev.Quiz.Application.Crosswords;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal static class CrosswordBuiltInProjection
{
    public static (IReadOnlyList<ViewModelBase> Roots, int ItemCount) Build(
        IReadOnlyList<BuiltInCrossword> builtIn,
        string searchText,
        IReadOnlyDictionary<string, bool> groupExpanded,
        bool isSearching)
    {
        var roots = new List<ViewModelBase>();
        var itemCount = 0;
        var filtered = Filter(builtIn, searchText).ToList();
        foreach (var grade in BuiltInCrosswords.GradeOrder)
        {
            var items = filtered.Where(item => item.Grade == grade).ToList();
            if (items.Count == 0)
            {
                continue;
            }

            itemCount += items.Count;
            roots.Add(BuildGradeGroup(grade, items, groupExpanded, isSearching));
        }

        return (roots, itemCount);
    }

    private static LibraryBuiltInGroupNodeViewModel BuildGradeGroup(
        int grade,
        List<BuiltInCrossword> items,
        IReadOnlyDictionary<string, bool> groupExpanded,
        bool isSearching)
    {
        var key = $"grade:{grade}";
        var defaultExpanded = grade == BuiltInCrosswords.GradeOrder[0];
        var gradeNode = new LibraryBuiltInGroupNodeViewModel(
            key,
            BuiltInCrosswords.GradeLabel(grade),
            isPrimaryGroup: true,
            GroupExpanded(groupExpanded, key, defaultExpanded, isSearching))
        {
            LeafCount = items.Count
        };
        foreach (var item in items)
        {
            gradeNode.Items.Add(new CrosswordBuiltInItemNodeViewModel(item));
        }

        return gradeNode;
    }

    private static bool GroupExpanded(
        IReadOnlyDictionary<string, bool> groupExpanded,
        string key,
        bool defaultExpanded,
        bool isSearching) =>
        isSearching
        || (groupExpanded.TryGetValue(key, out var expanded) ? expanded : defaultExpanded);

    private static IEnumerable<BuiltInCrossword> Filter(
        IReadOnlyList<BuiltInCrossword> builtIn,
        string searchText) =>
        builtIn.Where(item => MatchesSearch(item, searchText));

    private static bool MatchesSearch(BuiltInCrossword item, string searchText)
    {
        if (LibraryTreeProjection.MatchesTitleOrCode(item.Title, item.Code, searchText))
        {
            return true;
        }

        var query = searchText.Trim();
        return item.Source.Contains(query, StringComparison.CurrentCultureIgnoreCase)
            || BuiltInCrosswords.GradeLabel(item.Grade).Contains(query, StringComparison.CurrentCultureIgnoreCase);
    }
}
