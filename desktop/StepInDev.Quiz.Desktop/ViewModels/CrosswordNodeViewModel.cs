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
        RefreshMetadataText();
    }

    public void UpdateCode(string code)
    {
        if (SearchCode == code)
        {
            return;
        }

        SearchCode = code;
        RefreshMetadataText();
    }

    protected override string FormatDisplayTitle(string title) => CrosswordText.DisplayTitle(title);

    protected override void RefreshMetadataText()
    {
        SubtitleText = LibraryItemFormatting.FormatCrosswordSubtitle(UpdatedAt, DateTimeOffset.Now);
        ToolTipText = LibraryItemFormatting.FormatCrosswordToolTip(DisplayTitle, CreatedAt, UpdatedAt, SearchCode);
    }
}
