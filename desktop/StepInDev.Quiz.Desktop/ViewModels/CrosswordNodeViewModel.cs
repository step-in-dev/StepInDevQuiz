using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class CrosswordNodeViewModel : LibraryItemNodeViewModel
{
    public CrosswordNodeViewModel(CrosswordLibraryEntry entry)
        : base(entry.Id, entry.FolderId, CrosswordText.DisplayTitle(entry.Title))
    {
    }

    protected override string FormatDisplayTitle(string title) => CrosswordText.DisplayTitle(title);
}
