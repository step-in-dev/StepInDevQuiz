using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal static class TypingBuiltInProjection
{
    public static (IReadOnlyList<ViewModelBase> Roots, int ItemCount) Build(
        IReadOnlyList<BuiltInTypingText> builtIn,
        TypingLanguage? languageFilter,
        string searchText,
        IReadOnlyDictionary<string, bool> groupExpanded,
        bool isSearching)
    {
        var roots = new List<ViewModelBase>();
        var itemCount = 0;
        var filtered = Filter(builtIn, languageFilter, searchText).ToList();
        foreach (var language in new[] { TypingLanguage.Ru, TypingLanguage.En, TypingLanguage.Be })
        {
            var texts = filtered.Where(item => item.Language == language).ToList();
            if (texts.Count == 0)
            {
                continue;
            }

            itemCount += texts.Count;
            if (languageFilter is null)
            {
                roots.Add(BuildLanguageGroup(language, texts, languageFilter, groupExpanded, isSearching));
                continue;
            }

            roots.AddRange(BuildCategoryGroups(language, texts, languageFilter, groupExpanded, isSearching));
        }

        return (roots, itemCount);
    }

    private static LibraryBuiltInGroupNodeViewModel BuildLanguageGroup(
        TypingLanguage language,
        List<BuiltInTypingText> texts,
        TypingLanguage? languageFilter,
        IReadOnlyDictionary<string, bool> groupExpanded,
        bool isSearching)
    {
        var key = "lang:" + language;
        var languageNode = new LibraryBuiltInGroupNodeViewModel(
            key,
            TypingUiCopy.LanguageDisplayName(language),
            isPrimaryGroup: true,
            GroupExpanded(groupExpanded, key, language == TypingLanguage.Ru, isSearching))
        {
            LeafCount = texts.Count
        };
        foreach (var categoryNode in BuildCategoryGroups(
                     language, texts, languageFilter, groupExpanded, isSearching))
        {
            languageNode.Items.Add(categoryNode);
        }

        return languageNode;
    }

    private static IEnumerable<LibraryBuiltInGroupNodeViewModel> BuildCategoryGroups(
        TypingLanguage language,
        List<BuiltInTypingText> texts,
        TypingLanguage? languageFilter,
        IReadOnlyDictionary<string, bool> groupExpanded,
        bool isSearching)
    {
        foreach (var category in new[]
                 {
                     TypingCategory.Warmup,
                     TypingCategory.General,
                     TypingCategory.Informatics,
                     TypingCategory.Hard
                 })
        {
            var group = texts.Where(item => item.Category == category).ToList();
            if (group.Count == 0)
            {
                continue;
            }

            var key = CategoryKey(languageFilter, language, category);
            var defaultExpanded = category == TypingCategory.Warmup
                && (languageFilter is not null || language == TypingLanguage.Ru);
            var categoryNode = new LibraryBuiltInGroupNodeViewModel(
                key,
                TypingUiCopy.CategoryLabel(category),
                isPrimaryGroup: false,
                GroupExpanded(groupExpanded, key, defaultExpanded, isSearching))
            {
                LeafCount = group.Count
            };
            foreach (var text in group)
            {
                categoryNode.Items.Add(new TypingBuiltInItemNodeViewModel(text));
            }

            yield return categoryNode;
        }
    }

    private static string CategoryKey(
        TypingLanguage? languageFilter,
        TypingLanguage language,
        TypingCategory category) =>
        languageFilter is null
            ? $"cat:{language}:{category}"
            : $"filter:cat:{language}:{category}";

    private static bool GroupExpanded(
        IReadOnlyDictionary<string, bool> groupExpanded,
        string key,
        bool defaultExpanded,
        bool isSearching) =>
        isSearching
        || (groupExpanded.TryGetValue(key, out var expanded) ? expanded : defaultExpanded);

    private static IEnumerable<BuiltInTypingText> Filter(
        IReadOnlyList<BuiltInTypingText> builtIn,
        TypingLanguage? languageFilter,
        string searchText) =>
        builtIn.Where(item =>
            (languageFilter is null || item.Language == languageFilter)
            && MatchesSearch(item.Title, item.Code, searchText));

    private static bool MatchesSearch(string title, string code, string searchText)
    {
        if (string.IsNullOrWhiteSpace(searchText))
        {
            return true;
        }

        var query = searchText.Trim();
        return title.Contains(query, StringComparison.CurrentCultureIgnoreCase)
            || code.Contains(query, StringComparison.OrdinalIgnoreCase);
    }
}
