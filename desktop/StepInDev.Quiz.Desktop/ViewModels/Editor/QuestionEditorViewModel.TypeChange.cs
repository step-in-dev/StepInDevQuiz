using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class QuestionEditorViewModel
{
    partial void OnTypeChanged(QuestionType value)
    {
        if (_suppressSideEffects)
        {
            return;
        }

        if (value == QuestionType.OpenText)
        {
            Choices.Clear();
            NotifyChoiceAddabilityChanged();
            Editor.NotifyEdited();
            return;
        }

        AcceptedAnswer = string.Empty;
        OpenText.LoadFrom(null);

        if (value != QuestionType.Matching)
        {
            ClearMatches();
        }

        if (value == QuestionType.Order)
        {
            ClearCorrectMarks();
            EnsureOrderStepCount();
        }
        else if (value == QuestionType.Matching)
        {
            ClearCorrectMarks();
            EnsureMatchingPairCount();
        }
        else if (value == QuestionType.SingleChoice)
        {
            CollapseToSingleCorrectChoice();
        }

        foreach (var choice in Choices)
        {
            choice.NotifyRadioGroupNameChanged();
        }

        NotifyChoiceAddabilityChanged();
        Editor.NotifyEdited();
    }

    private void ClearCorrectMarks()
    {
        foreach (var choice in Choices)
        {
            if (choice.IsCorrect)
            {
                choice.IsCorrect = false;
            }
        }
    }

    private void ClearMatches()
    {
        foreach (var choice in Choices)
        {
            if (choice.Match.Length > 0)
            {
                choice.Match = string.Empty;
            }
        }
    }

    private void EnsureMatchingPairCount()
    {
        while (Choices.Count < QuizLimits.MinMatchingPairs)
        {
            Choices.Add(ChoiceEditorViewModel.CreateNew(this));
        }

        while (Choices.Count > QuizLimits.MaxMatchingPairs)
        {
            Choices.RemoveAt(Choices.Count - 1);
        }

        NotifyChoiceAddabilityChanged();
    }

    private void EnsureOrderStepCount()
    {
        while (Choices.Count < QuizLimits.MinOrderSteps)
        {
            Choices.Add(ChoiceEditorViewModel.CreateNew(this));
        }

        while (Choices.Count > QuizLimits.MaxChoicesPerQuestion)
        {
            Choices.RemoveAt(Choices.Count - 1);
        }

        NotifyChoiceAddabilityChanged();
    }

    private void CollapseToSingleCorrectChoice()
    {
        var kept = false;
        foreach (var choice in Choices)
        {
            if (!choice.IsCorrect)
            {
                continue;
            }

            if (kept)
            {
                choice.IsCorrect = false;
            }
            else
            {
                kept = true;
            }
        }
    }
}
