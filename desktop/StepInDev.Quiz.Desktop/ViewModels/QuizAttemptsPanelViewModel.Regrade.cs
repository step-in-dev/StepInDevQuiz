using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizAttemptsPanelViewModel
{
    private AttemptAnswerActions? CreateAttemptActions()
    {
        if (_quizId is not Guid quizId)
        {
            return null;
        }

        return new AttemptAnswerActions(
            quizId,
            (attemptId, questionId, points, cancellationToken) =>
                _shell.Services.For<IQuizAttemptService>().UseAsync(service =>
                    service.OverrideQuestionGrade(attemptId, questionId, points, cancellationToken)),
            (quiz, questionId, answer, cancellationToken) =>
                _shell.Services.For<IQuizAttemptService>().UseAsync(service =>
                    service.AcceptOpenTextAnswerForQuiz(quiz, questionId, answer, cancellationToken)),
            (questionId, answer) =>
                _selectedEditor() is not { } editor
                || editor.Id != quizId
                || editor.TryMergePromotedOpenTextAnswer(questionId, answer),
            () =>
            {
                RefreshNow();
                ErrorAnalysis.NotifyContentChanged();
            });
    }
}
