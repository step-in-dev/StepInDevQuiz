using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed class CrosswordCellViewModel : ViewModelBase
{
    public CrosswordCellViewModel(char? letter, int? number, bool showLetter)
    {
        IsLetter = letter is not null;
        NumberText = number is > 0
            ? number.Value.ToString(CultureInfo.InvariantCulture)
            : string.Empty;
        LetterText = showLetter && letter is not null ? letter.Value.ToString() : string.Empty;
    }

    public bool IsLetter { get; }

    public bool IsEmpty => !IsLetter;

    public string NumberText { get; }

    public string LetterText { get; }
}
