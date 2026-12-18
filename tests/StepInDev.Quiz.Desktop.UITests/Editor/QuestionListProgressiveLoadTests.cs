using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using static StepInDev.Quiz.Desktop.UITests.Support.QuestionListHelpers;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class QuestionListProgressiveLoadTests
{
    [AvaloniaTest]
    public void IncrementalList_Attach_SeedsInitialBatchThenPreloadsUpToLimit()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var list = new IncrementalQuestionList();

        list.Attach(host.Editor.Questions);

        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.InitialBatchSize));
        Assert.That(list.IsPreloaded, Is.False);
        AssertPrefix(list, host.Editor.Questions);

        Dispatcher.UIThread.RunJobs();

        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.BackgroundPreloadLimit));
        Assert.That(list.IsPreloaded, Is.True);
        Assert.That(list.IsFullyLoaded, Is.False, "Cards past the preload limit wait for scrolling");
        AssertPrefix(list, host.Editor.Questions);
    }

    [AvaloniaTest]
    public void IncrementalList_ShortQuiz_BackgroundLoadsEverything()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(5));
        var list = new IncrementalQuestionList();

        list.Attach(host.Editor.Questions);
        Dispatcher.UIThread.RunJobs();

        Assert.That(list.Items, Has.Count.EqualTo(5));
        Assert.That(list.IsFullyLoaded, Is.True);
    }

    [AvaloniaTest]
    public void IncrementalList_Attach_CancelsPreviousBackgroundLoad()
    {
        using var firstHost = new EditorTestHost(
            QuizContentFixtures.ManyQuestionsQuiz(25, promptPrefix: "First"));
        using var secondHost = new EditorTestHost(
            QuizContentFixtures.ManyQuestionsQuiz(25, promptPrefix: "Second"));
        var list = new IncrementalQuestionList();
        list.Attach(firstHost.Editor.Questions);
        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.InitialBatchSize));

        list.Attach(secondHost.Editor.Questions);

        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.InitialBatchSize));
        Assert.That(list.Items[0], Is.SameAs(secondHost.Editor.Questions[0]));
        Dispatcher.UIThread.RunJobs();

        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.BackgroundPreloadLimit));
        AssertPrefix(list, secondHost.Editor.Questions);
        Assert.That(list.Items, Does.Not.Contain(firstHost.Editor.Questions[0]));
    }

    [AvaloniaTest]
    public void IncrementalList_CollectionChanges_KeepRealizedPrefix()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(12));
        var list = new IncrementalQuestionList();
        list.Attach(host.Editor.Questions);
        var source = host.Editor.Questions;

        source.Insert(0, QuestionEditorViewModel.CreateNew(host.Editor));
        AssertPrefix(list, source);

        source.RemoveAt(2);
        AssertPrefix(list, source);

        source.RemoveAt(10);
        AssertPrefix(list, source);

        source.Move(0, 1);
        AssertPrefix(list, source);

        source.Move(1, 9);
        AssertPrefix(list, source);
        Assert.That(list.Items, Has.Count.EqualTo(10));

        source.Move(9, 2);
        AssertPrefix(list, source);

        source.Clear();
        Assert.That(list.Items, Is.Empty);
        Assert.That(list.IsFullyLoaded, Is.True);
    }

    [AvaloniaTest]
    public void IncrementalList_DeletingRealizedQuestions_RefillsPreloadedPrefix()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(20));
        var list = new IncrementalQuestionList();
        list.Attach(host.Editor.Questions);
        Dispatcher.UIThread.RunJobs();
        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.BackgroundPreloadLimit));

        for (var i = 0; i < 5; i++)
        {
            host.Editor.Questions.RemoveAt(0);
        }

        Assert.That(list.Items, Has.Count.EqualTo(1));
        Dispatcher.UIThread.RunJobs();

        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.BackgroundPreloadLimit));
        AssertPrefix(list, host.Editor.Questions);
    }

    [AvaloniaTest]
    public void IncrementalList_Suspend_StopsBackgroundLoad_ResumePreloads()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var list = new IncrementalQuestionList();
        list.Attach(host.Editor.Questions);
        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.InitialBatchSize));

        list.Suspend();
        Dispatcher.UIThread.RunJobs();
        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.InitialBatchSize));
        Assert.That(list.IsPreloaded, Is.False);

        list.Resume();
        Dispatcher.UIThread.RunJobs();
        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.BackgroundPreloadLimit));
        Assert.That(list.IsPreloaded, Is.True);
        AssertPrefix(list, host.Editor.Questions);
    }

    [AvaloniaTest]
    public void AppendGeneratedQuestions_OnLargeQuiz_RealizesTheNewBatch()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(8));
        var (_, questionsList, _, _) = ShowEditor(host);
        Assert.That(questionsList.ItemCount, Is.EqualTo(IncrementalQuestionList.BackgroundPreloadLimit));

        host.Editor.AppendGeneratedQuestions(
            [
                QuizContentFixtures.SingleChoiceQuestion("G1"),
                QuizContentFixtures.SingleChoiceQuestion("G2"),
                QuizContentFixtures.SingleChoiceQuestion("G3")
            ],
            requestedCount: 3);
        Dispatcher.UIThread.RunJobs();

        Assert.That(questionsList.ItemCount, Is.EqualTo(11));
        AssertPrefix(questionsList.Items.Cast<QuestionEditorViewModel>().ToList(), host.Editor.Questions);
    }

    [AvaloniaTest]
    public void AppendGeneratedQuestions_FromResultsTab_PinsFirstNewCard()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(8));
        var (_, questionsList, scrollViewer, window) = ShowEditor(host);
        host.Editor.SelectResultsTabCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.That(host.Editor.IsQuestionsTabSelected, Is.False);

        host.Editor.AppendGeneratedQuestions(
            [
                QuizContentFixtures.SingleChoiceQuestion("G1"),
                QuizContentFixtures.SingleChoiceQuestion("G2"),
                QuizContentFixtures.SingleChoiceQuestion("G3")
            ],
            requestedCount: 3);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Editor.IsQuestionsTabSelected, Is.True);
        Assert.That(questionsList.ItemCount, Is.EqualTo(11));
        var card = FindQuestionCard(questionsList, 8);
        var top = card.TranslatePoint(new Point(0, 0), scrollViewer);
        Assert.That(top, Is.Not.Null);
        Assert.That(top!.Value.Y, Is.LessThan(24), "The first new card should sit at the top of the viewport");
    }

    [AvaloniaTest]
    public void LargeQuiz_ScrollingNearBottom_RealizesRemainingQuestions()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var (_, questionsList, scrollViewer, _) = ShowEditor(host);
        Assert.That(questionsList.ItemCount, Is.EqualTo(IncrementalQuestionList.BackgroundPreloadLimit));

        var previousCount = questionsList.ItemCount;
        for (var attempt = 0; attempt < 25 && questionsList.ItemCount < 25; attempt++)
        {
            scrollViewer.Offset = new Vector(0, Math.Max(1, scrollViewer.Extent.Height - scrollViewer.Viewport.Height));
            Dispatcher.UIThread.RunJobs();
            Assert.That(questionsList.ItemCount, Is.GreaterThan(previousCount), "Each scroll to the bottom realizes more cards");
            previousCount = questionsList.ItemCount;
        }

        Assert.That(questionsList.ItemCount, Is.EqualTo(25));
        AssertPrefix(questionsList.Items.Cast<QuestionEditorViewModel>().ToList(), host.Editor.Questions);
    }

    [AvaloniaTest]
    public void LargeQuiz_UltraTallWindow_TopsUpUntilScrollable()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var (_, questionsList, scrollViewer, window) = ShowEditor(host, height: 4000, runJobs: false);
        Assert.That(questionsList.ItemCount, Is.EqualTo(IncrementalQuestionList.InitialBatchSize));

        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.That(questionsList.ItemCount, Is.GreaterThan(IncrementalQuestionList.BackgroundPreloadLimit));
        Assert.That(questionsList.ItemCount, Is.LessThan(25), "Top-up stops once the list can scroll");
        Assert.That(
            scrollViewer.Extent.Height,
            Is.GreaterThan(scrollViewer.Viewport.Height),
            "The user must be able to scroll to reach the remaining questions");
    }

    [AvaloniaTest]
    public void LargeQuiz_UltraTallWindow_PreloadOnResultsTab_TopsUpOnReturnToQuestions()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var (_, questionsList, scrollViewer, window) = ShowEditor(host, height: 4000, runJobs: false);
        host.Editor.SelectResultsTabCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.That(
            questionsList.ItemCount,
            Is.EqualTo(IncrementalQuestionList.BackgroundPreloadLimit),
            "A hidden list has stale sizes and must not be topped up");

        host.Editor.SelectQuestionsTabCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.That(questionsList.ItemCount, Is.InRange(IncrementalQuestionList.BackgroundPreloadLimit + 1, 24));
        Assert.That(scrollViewer.Extent.Height, Is.GreaterThan(scrollViewer.Viewport.Height));
    }

    [AvaloniaTest]
    public void LargeQuiz_WindowGrowsTallerAfterPreload_TopsUpUntilScrollable()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var (_, questionsList, scrollViewer, window) = ShowEditor(host);
        Assert.That(questionsList.ItemCount, Is.EqualTo(IncrementalQuestionList.BackgroundPreloadLimit));

        window.Height = 4000;
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.That(questionsList.ItemCount, Is.InRange(IncrementalQuestionList.BackgroundPreloadLimit + 1, 24));
        Assert.That(scrollViewer.Extent.Height, Is.GreaterThan(scrollViewer.Viewport.Height));
    }

    [AvaloniaTest]
    public void LargeQuiz_UltraTallWindow_DeletingToppedUpCards_KeepsListScrollable()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var (_, questionsList, scrollViewer, window) = ShowEditor(host, height: 4000);
        window.UpdateLayout();
        Assert.That(questionsList.ItemCount, Is.GreaterThan(IncrementalQuestionList.BackgroundPreloadLimit));

        for (var i = 0; i < 4; i++)
        {
            host.Editor.RemoveQuestionCommand.Execute(host.Editor.Questions[0]);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.That(
                scrollViewer.Extent.Height,
                Is.GreaterThan(scrollViewer.Viewport.Height),
                $"After delete {i + 1}: {questionsList.ItemCount} of {host.Editor.Questions.Count} cards loaded but nothing to scroll");
        }
    }

    private static void AssertPrefix(IncrementalQuestionList list, ObservableCollection<QuestionEditorViewModel> source) =>
        AssertPrefix(list.Items, source);

    private static void AssertPrefix(
        IReadOnlyList<QuestionEditorViewModel> realized,
        ObservableCollection<QuestionEditorViewModel> source)
    {
        Assert.That(realized, Has.Count.LessThanOrEqualTo(source.Count));
        for (var i = 0; i < realized.Count; i++)
        {
            Assert.That(realized[i], Is.SameAs(source[i]), $"Realized item {i} should match source");
        }
    }
}
