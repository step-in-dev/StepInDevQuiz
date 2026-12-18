namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record MarkScaleChoice(Guid? Id, string Name)
{
    public override string ToString() => Name;
}
