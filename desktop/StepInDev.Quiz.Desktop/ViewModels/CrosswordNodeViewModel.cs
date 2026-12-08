using StepInDev.Quiz.Application.Crosswords;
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
