using StepInDev.Quiz.Domain.Quizzes;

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
            return OpenTextMatcher.IsMatch(answerText, question.AcceptedAnswer, question.OpenText.ToRule());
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
