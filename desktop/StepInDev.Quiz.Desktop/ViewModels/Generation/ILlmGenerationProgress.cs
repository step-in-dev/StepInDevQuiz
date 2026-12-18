namespace StepInDev.Quiz.Desktop.ViewModels;

public interface ILlmGenerationProgress
{
    string Status { get; }

    bool IsStatusError { get; }

    bool IsBusy { get; }

    ElapsedClock Elapsed { get; }

    string CurrentActivity { get; }

    string CurrentToolCall { get; }
}
