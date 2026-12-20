using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal static class TypingLibraryProjection
{
    public static void Rebuild(
        ICollection<TypingTreeNodeViewModel> customNodes,
        ICollection<TypingTreeNodeViewModel> builtInNodes,
        IReadOnlyList<TypingFolderSummary> folders,
        IReadOnlyList<TypingTextLibraryEntry> custom,
        IReadOnlyList<BuiltInTypingText> builtIn,
        TypingLanguage? languageFilter,
        string searchText)
    {
        customNodes.Clear();
        builtInNodes.Clear();
        var showLanguageBadge = languageFilter is null;
        customNodes.Add(new TypingSectionNodeViewModel("Мои тексты"));

        var filteredCustom = FilterCustom(custom, languageFilter, searchText).ToList();
        foreach (var folder in folders.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            if (!MatchesFolder(folder, filteredCustom, languageFilter, searchText))
            {
                continue;
            }

            customNodes.Add(new TypingFolderNodeViewModel(folder.Id, folder.Name));
            foreach (var text in FolderTexts(custom, folder, languageFilter, searchText, filteredCustom))
            {
                customNodes.Add(new TypingCustomTextNodeViewModel(text, showLanguageBadge));
            }
        }

        foreach (var text in filteredCustom.Where(item => item.FolderId is null))
        {
            customNodes.Add(new TypingCustomTextNodeViewModel(text, showLanguageBadge));
        }

        builtInNodes.Add(new TypingSectionNodeViewModel("Встроенные"));
        foreach (var language in new[] { TypingLanguage.Ru, TypingLanguage.En, TypingLanguage.Be })
        {
            var texts = FilterBuiltIn(builtIn, languageFilter, searchText)
                .Where(item => item.Language == language)
                .ToList();
            if (texts.Count == 0)
            {
                continue;
            }

            if (languageFilter is null)
            {
                builtInNodes.Add(new TypingBuiltInGroupNodeViewModel(TypingUiCopy.LanguageBadge(language)));
            }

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

                builtInNodes.Add(new TypingBuiltInGroupNodeViewModel(TypingUiCopy.CategoryLabel(category)));
                foreach (var text in group)
                {
                    builtInNodes.Add(new TypingBuiltInTextNodeViewModel(text, showLanguageBadge));
                }
            }
        }
    }

    private static IEnumerable<TypingTextLibraryEntry> FilterCustom(
        IReadOnlyList<TypingTextLibraryEntry> custom,
        TypingLanguage? languageFilter,
        string searchText) =>
        custom.Where(item => MatchesLanguage(item.Language, languageFilter)
            && MatchesSearch(item.Title, item.Code, searchText));

    private static IEnumerable<BuiltInTypingText> FilterBuiltIn(
        IReadOnlyList<BuiltInTypingText> builtIn,
        TypingLanguage? languageFilter,
        string searchText) =>
        builtIn.Where(item => MatchesLanguage(item.Language, languageFilter)
            && MatchesSearch(item.Title, item.Code, searchText));

    private static IEnumerable<TypingTextLibraryEntry> FolderTexts(
        IReadOnlyList<TypingTextLibraryEntry> custom,
        TypingFolderSummary folder,
        TypingLanguage? languageFilter,
        string searchText,
        IReadOnlyList<TypingTextLibraryEntry> filteredCustom)
    {
        if (FolderNameMatches(folder, searchText))
        {
            return custom.Where(item =>
                item.FolderId == folder.Id && MatchesLanguage(item.Language, languageFilter));
        }

        return filteredCustom.Where(item => item.FolderId == folder.Id);
    }

    private static bool FolderNameMatches(TypingFolderSummary folder, string searchText) =>
        !string.IsNullOrWhiteSpace(searchText)
        && folder.Name.Contains(searchText.Trim(), StringComparison.CurrentCultureIgnoreCase);

    private static bool MatchesFolder(
        TypingFolderSummary folder,
        IReadOnlyList<TypingTextLibraryEntry> filteredCustom,
        TypingLanguage? languageFilter,
        string searchText)
    {
        if (string.IsNullOrWhiteSpace(searchText))
        {
            return filteredCustom.Any(item => item.FolderId == folder.Id) || languageFilter is null;
        }

        return FolderNameMatches(folder, searchText)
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
