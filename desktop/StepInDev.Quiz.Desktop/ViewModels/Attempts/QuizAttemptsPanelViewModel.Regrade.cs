using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizAttemptsPanelViewModel
{
    private AttemptAnswersWindowController CreateAnswersController()
    {
        var controller = new AttemptAnswersWindowController(
            () => IsDisposed,
            () => Lifetime.Token,
            LoadAttemptDetailAsync);
        controller.ActionsFactory = CreateAttemptActions;
        controller.LoadImage = LoadAttemptImageAsync;
        return controller;
    }

    private Task<QuizImageData?> LoadAttemptImageAsync(
        string imageId,
        CancellationToken cancellationToken) =>
        Shell.Services.For<IQuizImageService>().UseAsync(service =>
            service.GetById(imageId, cancellationToken));

    private AttemptAnswerActions? CreateAttemptActions()
    {
        if (OwnerId is not Guid quizId)
        {
            return null;
        }

        return new AttemptAnswerActions(
            quizId,
            (attemptId, questionId, points, cancellationToken) =>
                Shell.Services.For<IQuizAttemptService>().UseAsync(service =>
                    service.OverrideQuestionGrade(attemptId, questionId, points, cancellationToken)),
            (quiz, questionId, answer, cancellationToken) =>
                Shell.Services.For<IQuizAttemptService>().UseAsync(service =>
                    service.AcceptOpenTextAnswerForQuiz(quiz, questionId, answer, cancellationToken)),
            (questionId, answer) =>
                SelectedEditor() is not { } editor
                || editor.Id != quizId
                || editor.TryMergePromotedOpenTextAnswer(questionId, answer),
            () =>
            {
                RefreshNow();
                ErrorAnalysis.NotifyContentChanged();
            });
    }
}
