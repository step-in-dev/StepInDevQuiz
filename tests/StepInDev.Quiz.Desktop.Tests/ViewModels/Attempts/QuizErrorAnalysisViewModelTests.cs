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

        Assert.That(view.SummaryText, Is.EqualTo("По 4 завершённым попыткам"));
        Assert.That(view.SortOrderText, Is.EqualTo("По порядку"));
        Assert.That(view.Questions[0].QuestionId, Is.EqualTo(easyId));

        view.SortByHardestCommand.Execute(null);

        Assert.That(view.SortHardestFirst, Is.True);
        Assert.That(view.SortOrderText, Is.EqualTo("Сначала сложные"));
        Assert.That(view.Questions[0].QuestionId, Is.EqualTo(hardId));
        Assert.That(view.Questions[0].CorrectPercentText, Is.EqualTo("20% верно"));
        Assert.That(view.Questions[0].IsLowSuccess, Is.True);

        view.SortByOrderCommand.Execute(null);

        Assert.That(view.SortHardestFirst, Is.False);
        Assert.That(view.SortOrderText, Is.EqualTo("По порядку"));
        Assert.That(view.Questions[0].QuestionId, Is.EqualTo(easyId));
    }

    [TestCase(1, "По 1 завершённой попытке")]
    [TestCase(2, "По 2 завершённым попыткам")]
    [TestCase(11, "По 11 завершённым попыткам")]
    [TestCase(21, "По 21 завершённой попытке")]
    public void ApplyReport_UsesDativeRussianPluralization(int submittedAttempts, string expected)
    {
        var view = new QuizErrorAnalysisViewModel(_ => { });
        view.ApplyReport(new QuizAnalyticsReport(
            Guid.NewGuid(),
            "Тест",
            submittedAttempts,
            DateTimeOffset.UtcNow,
            [Question(Guid.NewGuid(), 1, "Вопрос", 50, 1)]));

        Assert.That(view.SummaryText, Is.EqualTo(expected));
        Assert.That(view.HasError, Is.False);
    }

    [Test]
    public void ApplyReport_SubmittedAttemptsWithoutQuestions_ShowsReportEmptyCopy()
    {
        var view = new QuizErrorAnalysisViewModel(_ => { });
        view.ApplyReport(new QuizAnalyticsReport(
            Guid.NewGuid(),
            "Тест",
            3,
            DateTimeOffset.UtcNow,
            []));

        Assert.That(view.HasQuestions, Is.False);
        Assert.That(view.ShowEmptyState, Is.True);
        Assert.That(view.ShowLoading, Is.False);
        Assert.That(view.EmptyMessage, Is.EqualTo(QuizErrorAnalysisViewModel.NoQuestionsInReportMessage));
        Assert.That(view.SummaryText, Is.EqualTo("По 3 завершённым попыткам"));
    }

    [Test]
    public async Task Refresh_ShowsLoadingInsteadOfEmptyCopyWhileGetReportIsInFlight()
    {
        var quizId = Guid.NewGuid();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var view = new QuizErrorAnalysisViewModel(
            _ => { },
            async (_, _, cancellationToken) =>
            {
                started.TrySetResult();
                await release.Task.WaitAsync(cancellationToken);
                return new QuizAnalyticsReport(
                    quizId,
                    "Тест",
                    1,
                    DateTimeOffset.UtcNow,
                    [Question(Guid.NewGuid(), 1, "Вопрос", 50, 1)]);
            });

        view.SetVisible(true);
        view.NotifyRevision(quizId, 1, DateTimeOffset.UtcNow);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await WaitForAsync(() => view.ShowLoading);

        Assert.That(view.ShowEmptyState, Is.False);
        Assert.That(view.ShowLoading, Is.True);
        Assert.That(view.HasQuestions, Is.False);

        release.TrySetResult();
        await WaitForAsync(() => view.HasQuestions);

        Assert.That(view.IsLoading, Is.False);
        Assert.That(view.ShowLoading, Is.False);
    }

    [Test]
    public async Task Refresh_StaleInFlightLoad_DoesNotLeaveLoadingStuck()
    {
        var quizId = Guid.NewGuid();
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var view = new QuizErrorAnalysisViewModel(
            _ => { },
            async (_, _, cancellationToken) =>
            {
                var call = Interlocked.Increment(ref calls);
                if (call == 1)
                {
                    firstStarted.TrySetResult();
                    await firstRelease.Task.WaitAsync(cancellationToken);
                    throw new InvalidOperationException("stale");
                }

                return new QuizAnalyticsReport(
                    quizId,
                    "Тест",
                    1,
                    DateTimeOffset.UtcNow,
                    [Question(Guid.NewGuid(), 1, "Вопрос", 50, 1)]);
            });

        view.SetVisible(true);
        view.NotifyRevision(quizId, 1, DateTimeOffset.UtcNow);
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await WaitForAsync(() => view.IsLoading);

        view.NotifyContentChanged();
        firstRelease.TrySetResult();
        await WaitForAsync(() => view.HasQuestions);

        Assert.That(view.IsLoading, Is.False);
        Assert.That(view.HasError, Is.False);
        Assert.That(view.RetryCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void ApplyReport_ZeroSubmittedAttempts_ShowsEmptyMessageEvenIfQuestionsPresent()
    {
        var view = new QuizErrorAnalysisViewModel(_ => { });
        view.ApplyReport(new QuizAnalyticsReport(
            Guid.NewGuid(),
            "Тест",
            0,
            DateTimeOffset.UtcNow,
            [Question(Guid.NewGuid(), 1, "Есть", 0, 0)]));

        Assert.That(view.HasQuestions, Is.False);
        Assert.That(view.Questions, Is.Empty);
        Assert.That(view.SummaryText, Is.Empty);
        Assert.That(view.HasError, Is.False);
        Assert.That(view.EmptyMessage, Is.EqualTo(QuizErrorAnalysisViewModel.NoSubmittedAttemptsMessage));
    }

    [Test]
    public async Task RetryCommand_RecoversAfterLoadError()
    {
        var quizId = Guid.NewGuid();
        var questionId = Guid.NewGuid();
        var calls = 0;
        var view = new QuizErrorAnalysisViewModel(
            _ => { },
            (_, _, _) =>
            {
                calls++;
                if (calls == 1)
                {
                    throw new InvalidOperationException("database is locked");
                }

                return Task.FromResult(new QuizAnalyticsReport(
                    quizId,
                    "Тест",
                    1,
                    DateTimeOffset.UtcNow,
                    [Question(questionId, 1, "Вопрос", 50, 1)]));
            });

        view.SetVisible(true);
        view.NotifyRevision(quizId, 1, DateTimeOffset.UtcNow);
        await WaitForAsync(() => view.HasError);

        Assert.That(view.HasQuestions, Is.False);
        Assert.That(view.EmptyMessage, Does.Contain("database is locked"));

        await view.RetryCommand.ExecuteAsync(null);
        await WaitForAsync(() => view.HasQuestions);

        Assert.That(view.HasError, Is.False);
        Assert.That(view.Questions[0].QuestionId, Is.EqualTo(questionId));
        Assert.That(calls, Is.EqualTo(2));
    }

    [Test]
    public void Reset_PendingLoad_ShowsLoadingInsteadOfEmptyCopy()
    {
        var view = new QuizErrorAnalysisViewModel(_ => { });
        view.SetVisible(true);
        view.Reset(pendingLoad: true);

        Assert.That(view.ShowLoading, Is.True);
        Assert.That(view.ShowEmptyState, Is.False);
        Assert.That(view.EmptyMessage, Is.EqualTo(string.Empty));
    }

    [Test]
    public void Reset_WithoutPendingLoad_ShowsNoSubmittedAttempts()
    {
        var view = new QuizErrorAnalysisViewModel(_ => { });
        view.SetVisible(true);
        view.Reset(pendingLoad: true);
        view.Reset();

        Assert.That(view.IsLoading, Is.False);
        Assert.That(view.ShowLoading, Is.False);
        Assert.That(view.ShowEmptyState, Is.True);
        Assert.That(view.EmptyMessage, Is.EqualTo(QuizErrorAnalysisViewModel.NoSubmittedAttemptsMessage));
    }

    [Test]
    public void Reset_PendingLoadThenZeroRevision_ClearsLoading()
    {
        var view = new QuizErrorAnalysisViewModel(
            _ => { },
            (_, _, _) => Task.FromException<QuizAnalyticsReport>(
                new InvalidOperationException("should not load a report for 0 attempts")));
        view.SetVisible(true);
        view.Reset(pendingLoad: true);

        view.NotifyRevision(Guid.NewGuid(), submittedCount: 0, latest: null);

        Assert.That(view.IsLoading, Is.False);
        Assert.That(view.ShowLoading, Is.False);
        Assert.That(view.ShowEmptyState, Is.True);
        Assert.That(view.EmptyMessage, Is.EqualTo(QuizErrorAnalysisViewModel.NoSubmittedAttemptsMessage));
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
        Assert.That(view.ShowEmptyState, Is.True);
        Assert.That(view.ShowLoading, Is.False);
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
        Assert.That(
            view.Questions[0].CountsText,
            Is.EqualTo("Нет ответов · Верно 0 · Неверно 0 · Без ответа 0"));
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
        Assert.That(view.Questions[0].CorrectPercentText, Is.EqualTo("40% верно"));
        Assert.That(
            view.Questions[0].CountsText,
            Is.EqualTo("40% верно · Верно 7 · Неверно 1 · Без ответа 2"));
    }

    [Test]
    public void Row_UsesPromptOnly_WithoutChoiceMatchingOrOrderParts()
    {
        var view = new QuizErrorAnalysisViewModel(_ => { });
        view.ApplyReport(new QuizAnalyticsReport(
            Guid.NewGuid(),
            "Тест",
            7,
            DateTimeOffset.UtcNow,
            [
                new QuestionAnalytics(
                    Guid.NewGuid(),
                    1,
                    "Кто прав?",
                    QuizTakingService.SingleChoiceType,
                    false,
                    7,
                    1,
                    1,
                    0,
                    6,
                    14,
                    Choices:
                    [
                        new ChoiceFrequency(Guid.NewGuid(), "Аня", true, 1, 14),
                        new ChoiceFrequency(Guid.NewGuid(), "3fdfd", false, 1, 14)
                    ]),
                new QuestionAnalytics(
                    Guid.NewGuid(),
                    2,
                    "Сопоставь функцию Python с её назначением.",
                    QuizTakingService.MatchingType,
                    false,
                    7,
                    2,
                    1,
                    1,
                    5,
                    14,
                    Matching: new MatchingAnalytics(
                    [
                        new MatchingTermAnalytics(
                            "str",
                            "преобразует значение в строку",
                            1,
                            1,
                            [new WrongTextFrequency("преобразует значение в число с плавающей точкой", 1)])
                    ])),
                new QuestionAnalytics(
                    Guid.NewGuid(),
                    3,
                    "Расставь строки программы так, чтобы она вывела 13.",
                    QuizTakingService.OrderType,
                    false,
                    7,
                    2,
                    1,
                    1,
                    5,
                    14,
                    Order: new OrderAnalytics(
                        ["a = 5", "b = a * 2", "c = b + 3", "print(c)"],
                        [new WrongSequenceFrequency(["print(c)", "c = b + 3", "a = 5", "b = a * 2"], 1)]))
            ]));

        Assert.That(view.Questions[0].PromptPreview, Is.EqualTo("Кто прав?"));
        Assert.That(view.Questions[1].PromptPreview, Is.EqualTo("Сопоставь функцию Python с её назначением."));
        Assert.That(view.Questions[2].PromptPreview, Is.EqualTo("Расставь строки программы так, чтобы она вывела 13."));
        Assert.That(view.Questions.Select(row => row.CountsText), Has.All.Contains("% верно · Верно"));
        Assert.That(view.Questions.Select(row => row.CorrectPercentText), Has.All.Contains("% верно"));
        Assert.That(view.Questions[0].PromptPreview, Does.Not.Contain("3fdfd"));
        Assert.That(view.Questions[1].PromptPreview, Does.Not.Contain("преобразует значение в число"));
        Assert.That(view.Questions[2].PromptPreview, Does.Not.Contain("print(c)"));
    }

    [Test]
    public void PromptPreview_ReplacesFencedCodeWithInlineSnippet()
    {
        var preview = Preview("""
            Что выведет код?
            ```python
            print(5)
            ```
            """);

        Assert.That(preview, Is.EqualTo("Что выведет код? print(5)"));
        Assert.That(preview, Does.Not.Contain("`"));
    }

    [Test]
    public void PromptPreview_UnwrapsInlineBackticks()
    {
        Assert.That(Preview("Сколько будет `2 + 2`?"), Is.EqualTo("Сколько будет 2 + 2?"));
    }

    [Test]
    public void PromptPreview_CollapsesMarkdownTableNoise()
    {
        var preview = Preview("""
            Таблица:
            | 1 | 2 |
            | ---: | --- |
            | 3 | 4 |
            """);

        Assert.That(preview, Is.EqualTo("Таблица: 1 2 3 4"));
        Assert.That(preview, Does.Not.Contain("|"));
    }

    [Test]
    public void PromptPreview_UnwrapsEmphasisAndHeadings()
    {
        Assert.That(
            Preview("## **Важно:** ответ *здесь*"),
            Is.EqualTo("Важно: ответ здесь"));
    }

    private static string Preview(string prompt)
    {
        var view = new QuizErrorAnalysisViewModel(_ => { });
        view.ApplyReport(new QuizAnalyticsReport(
            Guid.NewGuid(),
            "Тест",
            1,
            DateTimeOffset.UtcNow,
            [Question(Guid.NewGuid(), 1, prompt, 50, 1)]));
        return view.Questions[0].PromptPreview;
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

    private static async Task WaitForAsync(Func<bool> condition, int timeoutMs = 2000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.Fail("Timed out waiting for error analysis to update.");
    }
}
