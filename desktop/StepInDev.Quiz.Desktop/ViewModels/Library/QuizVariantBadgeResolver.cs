using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// Moves «— вариант N» / «— варыянт N» / «— variant N» into a pinned «ВN» badge and marks
/// the base quiz «В1» when a sibling variant lives in the same folder (or the root).
/// </summary>
public static class QuizVariantBadgeResolver
{
    public static void Apply(IEnumerable<LibraryItemNodeViewModel> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        foreach (var group in items.OfType<QuizNodeViewModel>().GroupBy(node => node.FolderId))
        {
            var variantBases = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            var plain = new List<QuizNodeViewModel>();
            foreach (var node in group)
            {
                if (QuizVariantTitle.TryParseVariant(node.DisplayTitle, out var baseTitle, out var number))
                {
                    variantBases.Add(baseTitle);
                    node.ApplyVariantDisplay(baseTitle, $"В{number}");
                }
                else
                {
                    plain.Add(node);
                }
            }

            foreach (var node in plain)
            {
                var badge = variantBases.Contains(node.DisplayTitle.Trim()) ? "В1" : string.Empty;
                node.ApplyVariantDisplay(node.DisplayTitle, badge);
            }
        }
    }
}
