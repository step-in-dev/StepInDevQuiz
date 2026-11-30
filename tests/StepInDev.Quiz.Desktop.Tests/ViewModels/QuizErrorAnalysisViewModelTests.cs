using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizErrorAnalysisViewModelTests
{
    [Test]
    public void ApplyReport_OrdersByHardestWhenToggled()
    {
        var easyId = Guid.NewGuid();
        var hardId = Guid.NewGuid();
        var view = new QuizErrorAnalysisViewModel(_ => { });
        view.ApplyReport(new QuizAnalyticsReport(
            Guid.NewGuid(),
            "Тест",
            4,
            DateTimeOffset.UtcNow,
            [
                Question(easyId, 1, "Лёгкий", 90, 0),
                Question(hardId, 2, "Сложный", 20, 3)
            ]));

        Assert.That(view.SummaryText, Is.EqualTo("По 4 сданным попыткам"));
        Assert.That(view.Questions[0].QuestionId, Is.EqualTo(easyId));

        view.SortHardestFirst = true;

        Assert.That(view.Questions[0].QuestionId, Is.EqualTo(hardId));
        Assert.That(view.Questions[0].CorrectPercentText, Is.EqualTo("20% верно"));
        Assert.That(view.Questions[0].IsLowSuccess, Is.True);
    }

    [Test]
    public void ShowNoSubmittedAttempts_ClearsRows()
    {
        var view = new QuizErrorAnalysisViewModel(_ => { });
        view.ApplyReport(new QuizAnalyticsReport(
            Guid.NewGuid(),
            "Тест",
            1,
            DateTimeOffset.UtcNow,
            [Question(Guid.NewGuid(), 1, "Есть", 50, 1)]));
        view.ShowNoSubmittedAttempts();

        Assert.That(view.HasQuestions, Is.False);
        Assert.That(view.EmptyMessage, Is.EqualTo(QuizErrorAnalysisViewModel.NoSubmittedAttemptsMessage));
        Assert.That(view.Questions, Is.Empty);
    }

    [Test]
    public void UnseenQuestion_IsNotTreatedAsLowSuccess()
    {
        var view = new QuizErrorAnalysisViewModel(_ => { });
        view.ApplyReport(new QuizAnalyticsReport(
            Guid.NewGuid(),
            "Тест",
            3,
            DateTimeOffset.UtcNow,
            [
                new QuestionAnalytics(
                    Guid.NewGuid(),
                    1,
                    "Новый вопрос",
                    QuizTakingService.OpenTextType,
                    false,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0)
            ]));

        Assert.That(view.Questions[0].CorrectPercentText, Is.EqualTo("Нет ответов"));
        Assert.That(view.Questions[0].IsLowSuccess, Is.False);
        Assert.That(view.Questions[0].IsHighSuccess, Is.False);
        Assert.That(view.Questions[0].IsMediumSuccess, Is.False);
    }

    [Test]
    public void DiscussCommand_ForwardsQuestionId()
    {
        Guid? discussed = null;
        var questionId = Guid.NewGuid();
        var view = new QuizErrorAnalysisViewModel(id => discussed = id);
        view.ApplyReport(new QuizAnalyticsReport(
            Guid.NewGuid(),
            "Тест",
            2,
            DateTimeOffset.UtcNow,
            [Question(questionId, 1, "Вопрос", 40, 1)]));

        view.Questions[0].DiscussCommand.Execute(null);

        Assert.That(discussed, Is.EqualTo(questionId));
        Assert.That(view.Questions[0].BreakdownText, Does.Contain("«5»"));
    }

    private static QuestionAnalytics Question(
        Guid id,
        int number,
        string prompt,
        int percent,
        int wrongCount) =>
        new(
            id,
            number,
            prompt,
            QuizTakingService.SingleChoiceType,
            IsDeleted: false,
            SeenCount: 10,
            AnsweredCount: 8,
            CorrectCount: 10 - wrongCount - 2,
            WrongCount: wrongCount,
            SkippedCount: 2,
            CorrectPercent: percent,
            Choices:
            [
                new ChoiceFrequency(Guid.NewGuid(), "4", true, 6, 60),
                new ChoiceFrequency(Guid.NewGuid(), "5", false, wrongCount, percent)
            ]);
}
