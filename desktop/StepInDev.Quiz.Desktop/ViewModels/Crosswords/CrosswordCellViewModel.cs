using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed class CrosswordCellViewModel : ViewModelBase
{
    public CrosswordCellViewModel(char letter, int? number, double left, double top)
    {
        LetterText = letter.ToString();
        NumberText = number is > 0
            ? number.Value.ToString(CultureInfo.InvariantCulture)
            : string.Empty;
        Left = left;
        Top = top;
    }

    public double Left { get; }

    public double Top { get; }

    public string NumberText { get; }

    public string LetterText { get; }
}
