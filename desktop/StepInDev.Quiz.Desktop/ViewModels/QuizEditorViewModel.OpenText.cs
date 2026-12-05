namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class QuizEditorViewModel
{
    internal bool TryMergePromotedOpenTextAnswer(Guid questionId, string answerText)
    {
        var question = Questions.FirstOrDefault(item => item.Id == questionId);
        if (question is null || !question.IsOpenText)
        {
            return false;
        }

        if (!question.OpenText.TryAddAcceptedAnswer(answerText))
        {
            return false;
        }

        if (IsDirty)
        {
            NotifyEdited();
            return true;
        }

        _history.ReplaceTip(ToContent());
        RefreshReadiness();
        return true;
    }
}
