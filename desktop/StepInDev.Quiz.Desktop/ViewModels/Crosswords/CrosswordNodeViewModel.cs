using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class CrosswordNodeViewModel : LibraryItemNodeViewModel
{
    public CrosswordNodeViewModel(CrosswordLibraryEntry entry)
        : base(entry.Id, entry.FolderId, CrosswordText.DisplayTitle(entry.Title))
    {
        UpdatedAt = entry.UpdatedAt;
        CreatedAt = entry.CreatedAt;
        SearchCode = entry.Code;
        RefreshToolTip();
    }

    public void UpdateCode(string code) => SearchCode = code;

    protected override string FormatDisplayTitle(string title) => CrosswordText.DisplayTitle(title);

    protected override void RefreshToolTip()
    {
        ToolTipText = LibraryItemFormatting.FormatCrosswordToolTip(
            DisplayTitle, CreatedAt, UpdatedAt, ToolTipFolderName, ToolTipDisplayOffset);
    }
}

public sealed class CrosswordBuiltInItemNodeViewModel : LibraryBuiltInItemNodeViewModel
{
    public CrosswordBuiltInItemNodeViewModel(BuiltInCrossword crossword)
        : base(crossword.Id, crossword.Title, FormatToolTip(crossword))
    {
        ArgumentNullException.ThrowIfNull(crossword);
        Crossword = crossword;
    }

    public BuiltInCrossword Crossword { get; }

    private static string FormatToolTip(BuiltInCrossword crossword)
    {
        var count = crossword.Layout.PlacedCount;
        var words = $"{count} {RussianCopy.Plural(count, "слово", "слова", "слов")}";
        return $"{crossword.Title}\n{BuiltInCrosswords.GradeLabel(crossword.Grade)} · {crossword.Source} · {words}";
    }
}
