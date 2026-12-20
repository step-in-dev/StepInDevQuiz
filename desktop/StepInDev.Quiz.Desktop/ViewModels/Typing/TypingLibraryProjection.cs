using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal readonly record struct TypingLibraryProjectionCounts(int CustomTextCount, int BuiltInTextCount);

internal sealed record TypingLibraryProjectionRequest(
    IReadOnlyList<TypingFolderSummary> Folders,
    IReadOnlyList<TypingTextLibraryEntry> Custom,
    IReadOnlyList<BuiltInTypingText> BuiltIn,
    TypingLanguage? LanguageFilter,
    string SearchText,
    IReadOnlyDictionary<Guid, bool> CustomFolderExpanded,
    IReadOnlyDictionary<string, bool> BuiltInGroupExpanded)
{
    public bool IsSearching => !string.IsNullOrWhiteSpace(SearchText);

    public bool ShowLanguageBadge => LanguageFilter is null;
}

internal static class TypingLibraryProjection
{
    public static TypingLibraryProjectionCounts Rebuild(
        ICollection<TypingTreeNodeViewModel> customNodes,
        ICollection<TypingTreeNodeViewModel> builtInNodes,
        TypingLibraryProjectionRequest request)
    {
        builtInNodes.Clear();
        return new TypingLibraryProjectionCounts(
            RebuildCustom(customNodes, request),
            BuildBuiltInTree(builtInNodes, request));
    }

    public static int RebuildCustom(
        ICollection<TypingTreeNodeViewModel> customNodes,
        TypingLibraryProjectionRequest request)
    {
        customNodes.Clear();
        return BuildCustomTree(customNodes, request);
    }

    private static int BuildCustomTree(
        ICollection<TypingTreeNodeViewModel> customNodes,
        TypingLibraryProjectionRequest request)
    {
        var filteredCustom = FilterCustom(request).ToList();
        var customCount = 0;
        foreach (var folder in request.Folders.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            if (!MatchesFolder(folder, filteredCustom, request))
            {
                continue;
            }

            var folderNode = new TypingFolderNodeViewModel(folder.Id, folder.Name)
            {
                IsExpanded = FolderExpanded(request, folder.Id)
            };
            foreach (var text in FolderTexts(folder, filteredCustom, request))
            {
                folderNode.Items.Add(new TypingCustomTextNodeViewModel(text, request.ShowLanguageBadge));
                customCount++;
            }

            customNodes.Add(folderNode);
        }

        foreach (var text in filteredCustom.Where(item => item.FolderId is null))
        {
            customNodes.Add(new TypingCustomTextNodeViewModel(text, request.ShowLanguageBadge));
            customCount++;
        }

        return customCount;
    }

    private static int BuildBuiltInTree(
        ICollection<TypingTreeNodeViewModel> builtInNodes,
        TypingLibraryProjectionRequest request)
    {
        var builtInCount = 0;
        foreach (var language in new[] { TypingLanguage.Ru, TypingLanguage.En, TypingLanguage.Be })
        {
            var texts = FilterBuiltIn(request)
                .Where(item => item.Language == language)
                .ToList();
            if (texts.Count == 0)
            {
                continue;
            }

            builtInCount += texts.Count;
            if (request.LanguageFilter is null)
            {
                builtInNodes.Add(BuildLanguageGroup(language, texts, request));
                continue;
            }

            foreach (var categoryNode in BuildCategoryGroups(language, texts, request))
            {
                builtInNodes.Add(categoryNode);
            }
        }

        return builtInCount;
    }

    private static TypingBuiltInGroupNodeViewModel BuildLanguageGroup(
        TypingLanguage language,
        List<BuiltInTypingText> texts,
        TypingLibraryProjectionRequest request)
    {
        var key = "lang:" + language;
        var languageNode = new TypingBuiltInGroupNodeViewModel(
            key,
            TypingUiCopy.LanguageDisplayName(language),
            isLanguageGroup: true,
            GroupExpanded(request, key, language == TypingLanguage.Ru))
        {
            LeafCount = texts.Count
        };
        foreach (var categoryNode in BuildCategoryGroups(language, texts, request))
        {
            languageNode.Items.Add(categoryNode);
        }

        return languageNode;
    }

    private static IEnumerable<TypingBuiltInGroupNodeViewModel> BuildCategoryGroups(
        TypingLanguage language,
        List<BuiltInTypingText> texts,
        TypingLibraryProjectionRequest request)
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

            var key = CategoryKey(request, language, category);
            var defaultExpanded = category == TypingCategory.Warmup
                && (request.LanguageFilter is not null || language == TypingLanguage.Ru);
            var categoryNode = new TypingBuiltInGroupNodeViewModel(
                key,
                TypingUiCopy.CategoryLabel(category),
                isLanguageGroup: false,
                GroupExpanded(request, key, defaultExpanded))
            {
                LeafCount = group.Count
            };
            foreach (var text in group)
            {
                categoryNode.Items.Add(new TypingBuiltInTextNodeViewModel(text));
            }

            yield return categoryNode;
        }
    }

    private static string CategoryKey(
        TypingLibraryProjectionRequest request,
        TypingLanguage language,
        TypingCategory category) =>
        request.LanguageFilter is null
            ? $"cat:{language}:{category}"
            : $"filter:cat:{language}:{category}";

    private static bool FolderExpanded(TypingLibraryProjectionRequest request, Guid id) =>
        request.IsSearching
        || !request.CustomFolderExpanded.TryGetValue(id, out var expanded)
        || expanded;

    private static bool GroupExpanded(
        TypingLibraryProjectionRequest request,
        string key,
        bool defaultExpanded) =>
        request.IsSearching
        || (request.BuiltInGroupExpanded.TryGetValue(key, out var expanded) ? expanded : defaultExpanded);

    private static IEnumerable<TypingTextLibraryEntry> FilterCustom(TypingLibraryProjectionRequest request) =>
        request.Custom.Where(item => MatchesLanguage(item.Language, request.LanguageFilter)
            && MatchesSearch(item.Title, item.Code, request.SearchText));

    private static IEnumerable<BuiltInTypingText> FilterBuiltIn(TypingLibraryProjectionRequest request) =>
        request.BuiltIn.Where(item => MatchesLanguage(item.Language, request.LanguageFilter)
            && MatchesSearch(item.Title, item.Code, request.SearchText));

    private static IEnumerable<TypingTextLibraryEntry> FolderTexts(
        TypingFolderSummary folder,
        IReadOnlyList<TypingTextLibraryEntry> filteredCustom,
        TypingLibraryProjectionRequest request)
    {
        if (FolderNameMatches(folder, request.SearchText))
        {
            return request.Custom.Where(item =>
                item.FolderId == folder.Id && MatchesLanguage(item.Language, request.LanguageFilter));
        }

        return filteredCustom.Where(item => item.FolderId == folder.Id);
    }

    private static bool FolderNameMatches(TypingFolderSummary folder, string searchText) =>
        !string.IsNullOrWhiteSpace(searchText)
        && folder.Name.Contains(searchText.Trim(), StringComparison.CurrentCultureIgnoreCase);

    private static bool MatchesFolder(
        TypingFolderSummary folder,
        IReadOnlyList<TypingTextLibraryEntry> filteredCustom,
        TypingLibraryProjectionRequest request)
    {
        if (!request.IsSearching)
        {
            return true;
        }

        return FolderNameMatches(folder, request.SearchText)
            || filteredCustom.Any(item => item.FolderId == folder.Id);
    }

    private static bool MatchesLanguage(TypingLanguage language, TypingLanguage? languageFilter) =>
        languageFilter is null || languageFilter == language;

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
