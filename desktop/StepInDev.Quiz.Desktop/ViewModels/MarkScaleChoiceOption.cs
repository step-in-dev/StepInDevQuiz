namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed class MarkScaleChoiceOption
{
    public MarkScaleChoiceOption(Guid id, string name, bool isChecked)
    {
        Id = id;
        Name = name;
        IsChecked = isChecked;
    }

    public Guid Id { get; }

    public string Name { get; }

    public bool IsChecked { get; }

    /// <summary>Keeps the checkmark column width stable when unchecked.</summary>
    public double CheckOpacity => IsChecked ? 1 : 0;
}
