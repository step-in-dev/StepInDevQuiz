using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizRunStripAndGapTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private static readonly string[] ExpectedGroupedNames = ["Ann", "Bob", "Zoe"];

    // --- QuizRunsController strip ---

    [Test]
    public void VisibleChips_CappedAtFour_OverflowHasRest()
    {
        var quizId = Guid.NewGuid();
        var runs = Enumerable.Range(0, 6)
            .Select(i => Run(quizId, $"Группа {i}", active: i == 0, attempts: i + 1))
            .ToList();
        var controller = CreateController(quizId, runs);

        Assert.That(controller.VisibleChips, Has.Count.EqualTo(QuizRunsController.MaxVisibleChips));
        Assert.That(controller.VisibleChips.Select(chip => chip.RunId),
            Is.EqualTo(runs.Take(4).Select(run => run.Id)));
        Assert.That(controller.OverflowItems, Has.Count.EqualTo(2));
        Assert.That(controller.OverflowItems.Select(item => item.RunId),
            Is.EqualTo(runs.Skip(4).Select(run => run.Id)));
        Assert.That(controller.HasOverflowRuns, Is.True);
        Assert.That(controller.OverflowButtonText, Is.EqualTo("Ещё (2)"));
        Assert.That(controller.AllRunsChip?.ChipText, Is.EqualTo($"Все ({runs.Sum(r => r.AttemptCount)})"));
    }

    [Test]
    public void SelectedOlderRun_PromotedIntoFourthVisibleSlot()
    {
        var quizId = Guid.NewGuid();
        var runs = Enumerable.Range(0, 6)
            .Select(i => Run(quizId, $"Группа {i}", active: i == 0, attempts: 1))
            .ToList();
        var controller = CreateController(quizId, runs);
        var bumped = runs[3];
        var selected = runs[5];

        controller.Select(selected.Id);

        Assert.That(controller.VisibleChips.Select(chip => chip.RunId),
            Does.Contain(selected.Id));
        Assert.That(controller.VisibleChips[^1].RunId, Is.EqualTo(selected.Id));
        Assert.That(controller.VisibleChips[^1].IsSelected, Is.True);
        Assert.That(controller.VisibleChips.Select(chip => chip.RunId),
            Does.Not.Contain(bumped.Id));
        Assert.That(controller.OverflowItems.Select(item => item.RunId),
            Is.EqualTo(new[] { bumped.Id, runs[4].Id }));
    }

    [Test]
    public void ViewingArchivedRun_BannerNamesActiveGroup()
    {
        var quizId = Guid.NewGuid();
        var archived = Run(quizId, "5 «А»", active: false, attempts: 2);
        var active = Run(quizId, "5 «Б»", active: true, attempts: 3);
        var controller = CreateController(quizId, [active, archived]);

        Assert.That(controller.IsViewingArchivedRun, Is.False);
        Assert.That(controller.ActiveRun?.Id, Is.EqualTo(active.Id));

        controller.Select(archived.Id);

        Assert.That(controller.IsViewingArchivedRun, Is.True);
        Assert.That(controller.ArchivedBannerText,
            Is.EqualTo("Просмотр прошлой группы · Новые попытки идут в «5 «Б»»"));

        controller.Select(null);
        Assert.That(controller.IsViewingArchivedRun, Is.False);

        controller.Select(active.Id);
        Assert.That(controller.IsViewingArchivedRun, Is.False);
    }

    [Test]
    public void AllChip_SelectedOnlyInAllRunsMode()
    {
        var quizId = Guid.NewGuid();
        var active = Run(quizId, "5 «Б»", active: true, attempts: 3);
        var archived = Run(quizId, "5 «А»", active: false, attempts: 2);
        var controller = CreateController(quizId, [active, archived]);

        Assert.That(controller.AllRunsChip?.IsSelected, Is.False);
        Assert.That(controller.VisibleChips.Single(chip => chip.RunId == active.Id).IsSelected, Is.True);

        controller.Select(null);

        Assert.That(controller.AllRunsChip?.IsSelected, Is.True);
        Assert.That(controller.VisibleChips.Any(chip => chip.IsSelected), Is.False);
        Assert.That(controller.AllChipText, Is.EqualTo("Все (5)"));
    }

    [Test]
    public void ShowClearAllAttempts_OneRunTrue_TwoRunsSpecificFalse()
    {
        var quizId = Guid.NewGuid();
        var single = Run(quizId, "5 «А»", active: true, attempts: 2);
        var controller = CreateController(quizId, [single]);

        Assert.That(controller.ShowClearAllAttempts, Is.True);
        Assert.That(controller.ClearAttemptsHeader, Is.EqualTo("Очистить результаты…"));

        var other = Run(quizId, "5 «Б»", active: true, attempts: 1);
        var twoRunController = CreateController(quizId, [other, single with { IsActive = false }]);

        Assert.That(twoRunController.ShowClearAllAttempts, Is.False);
        twoRunController.Select(null);
        Assert.That(twoRunController.ShowClearAllAttempts, Is.True);
        Assert.That(twoRunController.ClearAttemptsHeader, Is.EqualTo("Очистить все результаты…"));
    }

    [Test]
    public void ChipProperties_ActiveDotMenuAndTooltips()
    {
        var quizId = Guid.NewGuid();
        var active = Run(quizId, "5 «Б»", active: true, attempts: 4);
        var archived = Run(quizId, "5 «А»", active: false, attempts: 12);
        var controller = CreateController(quizId, [active, archived]);

        var activeChip = controller.VisibleChips.Single(chip => chip.RunId == active.Id);
        Assert.That(activeChip.IsActive, Is.True);
        Assert.That(activeChip.ChipText, Is.EqualTo("5 «Б» (4)"));
        Assert.That(activeChip.ShowChipMenuButton, Is.True);
        Assert.That(activeChip.CanMakeActive, Is.False);
        Assert.That(activeChip.ToolTipText,
            Is.EqualTo("5 «Б» — текущая группа. Сюда попадают новые попытки учеников."));

        var archivedChip = controller.VisibleChips.Single(chip => chip.RunId == archived.Id);
        Assert.That(archivedChip.IsActive, Is.False);
        Assert.That(archivedChip.ShowChipMenuButton, Is.False);
        Assert.That(archivedChip.CanMakeActive, Is.True);
        Assert.That(archivedChip.ToolTipText,
            Is.EqualTo("5 «А» — прошлая группа (12). ПКМ для действий."));

        Assert.That(controller.AllRunsChip?.ToolTipText,
            Is.EqualTo("Показать попытки всех групп вместе"));
        Assert.That(controller.OverflowItems, Is.Empty);

        controller.Select(archived.Id);
        var overflowHeaderRun = Run(quizId, "5 «В»", active: false, attempts: 1);
        Assert.That(QuizRunMenuItemViewModel.Run(active, null).Header,
            Does.Contain("• текущая"));
        Assert.That(QuizRunMenuItemViewModel.Run(overflowHeaderRun, null).Header,
            Is.EqualTo("5 «В» (1)"));
    }

    // --- RunSplitGapDetector ---

    [Test]
    public void Detect_GapAtLeast25MinutesWithTwoAfter_ReturnsSuggestion()
    {
        var runId = Guid.NewGuid();
        var rows = new[]
        {
            Row("Ann", runId, T0),
            Row("Bob", runId, T0.AddMinutes(5)),
            Row("Cara", runId, T0.AddMinutes(35)),
            Row("Dan", runId, T0.AddMinutes(40)),
        };

        var suggestion = RunSplitGapDetector.Detect(runId, rows);

        Assert.That(suggestion, Is.Not.Null);
        Assert.That(suggestion!.PivotAttemptId, Is.EqualTo(rows[2].Id));
        Assert.That(suggestion.PivotOpenedAt, Is.EqualTo(T0.AddMinutes(35)));
        Assert.That(suggestion.MovedCount, Is.EqualTo(2));
    }

    [Test]
    public void Detect_SingleLatecomerAfterGap_ReturnsNull()
    {
        var runId = Guid.NewGuid();
        var rows = new[]
        {
            Row("Ann", runId, T0),
            Row("Bob", runId, T0.AddMinutes(5)),
            Row("Cara", runId, T0.AddMinutes(40)),
        };

        Assert.That(RunSplitGapDetector.Detect(runId, rows), Is.Null);
    }

    [Test]
    public void Detect_GapBelow25Minutes_ReturnsNull()
    {
        var runId = Guid.NewGuid();
        var rows = new[]
        {
            Row("Ann", runId, T0),
            Row("Bob", runId, T0.AddMinutes(5)),
            Row("Cara", runId, T0.AddMinutes(29)),
            Row("Dan", runId, T0.AddMinutes(35)),
        };

        Assert.That(RunSplitGapDetector.Detect(runId, rows), Is.Null);
    }

    [Test]
    public void Detect_MultipleGaps_PicksLatestQualifying()
    {
        var runId = Guid.NewGuid();
        var rows = new[]
        {
            Row("Ann", runId, T0),
            Row("Bob", runId, T0.AddMinutes(40)),
            Row("Cara", runId, T0.AddMinutes(45)),
            Row("Dan", runId, T0.AddMinutes(90)),
            Row("Eve", runId, T0.AddMinutes(95)),
        };

        var suggestion = RunSplitGapDetector.Detect(runId, rows);

        Assert.That(suggestion, Is.Not.Null);
        Assert.That(suggestion!.PivotAttemptId, Is.EqualTo(rows[3].Id));
        Assert.That(suggestion.MovedCount, Is.EqualTo(2));
    }

    [Test]
    public void Detect_IgnoresAttemptsOfOtherRuns()
    {
        var runId = Guid.NewGuid();
        var otherRunId = Guid.NewGuid();
        var rows = new[]
        {
            Row("Ann", runId, T0),
            Row("Bob", runId, T0.AddMinutes(5)),
            Row("Cara", otherRunId, T0.AddMinutes(35)),
            Row("Dan", otherRunId, T0.AddMinutes(40)),
        };

        Assert.That(RunSplitGapDetector.Detect(runId, rows), Is.Null);
    }

    // --- Panel integration ---

    [Test]
    public async Task TabHeader_PreservesTotalForNewEmptyActiveGroup()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();

        Assert.That(fx.Host.Panel.TabHeader, Is.EqualTo("Результаты (3)"));
        Assert.That(fx.Host.Panel.ShowOverflow, Is.False);

        var newRunId = Guid.NewGuid();
        var newRun = Run(fx.Quiz.Id, "5 «В»", active: true, attempts: 0) with { Id = newRunId };
        var archivedActive = fx.ActiveRun with { IsActive = false };
        fx.Host.Runs.Seed(fx.Quiz.Id,
            new QuizRunsOverview([fx.FirstRun, archivedActive, newRun], T0));
        fx.Host.Runs.StartNewResult = newRun;

        await fx.Host.Panel.StartNewRunCommand.ExecuteAsync("5 «В»");

        await AttemptsPanelTestHost.WaitForAsync(() =>
            fx.Host.Panel.RunsController.SelectedRunId == newRunId
            && fx.Host.Panel.Attempts.Count == 0);
        Assert.That(fx.Host.Panel.TabHeader, Is.EqualTo("Результаты (3)"));
        Assert.That(fx.Host.Panel.EmptyMessage, Does.Contain("«5 «В»»"));
    }

    [Test]
    public async Task AllRuns_AttemptsGroupedUnderHeadersWithZebraReset()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        fx.Host.Panel.SelectRunByIdCommand.Execute(null);

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Panel.Attempts.Count == 3);

        var rows = fx.Host.Panel.Attempts.ToList();
        Assert.That(rows.Select(row => row.FullName), Is.EqualTo(ExpectedGroupedNames));

        var ann = rows.Single(row => row.FullName == "Ann");
        Assert.That(ann.ShowRunGroupHeader, Is.True);
        Assert.That(ann.RunGroupHeaderText, Is.EqualTo("5 «А» · 1"));
        Assert.That(ann.IsRunGroupActive, Is.False);
        Assert.That(ann.IsAlternateRow, Is.False);
        Assert.That(ann.RunLabel, Is.EqualTo("5 «А»"));

        var bob = rows.Single(row => row.FullName == "Bob");
        Assert.That(bob.ShowRunGroupHeader, Is.True);
        Assert.That(bob.RunGroupHeaderText, Is.EqualTo("5 «Б» · 2"));
        Assert.That(bob.IsRunGroupActive, Is.True);
        Assert.That(bob.IsAlternateRow, Is.False);

        var zoe = rows.Single(row => row.FullName == "Zoe");
        Assert.That(zoe.ShowRunGroupHeader, Is.False);
        Assert.That(zoe.IsAlternateRow, Is.True);

        Assert.That(fx.Host.Panel.ShowOverflow, Is.True);
    }

    [Test]
    public async Task SplitMenuHeader_ShowsCountAndLocalTime()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        var bob = fx.Host.Panel.Attempts.Single(row => row.FullName == "Bob");
        var zoe = fx.Host.Panel.Attempts.Single(row => row.FullName == "Zoe");
        var time = bob.OpenedAt.ToLocalTime().ToString("HH:mm", CultureInfo.CurrentCulture);

        Assert.That(bob.CanSplit, Is.True);
        Assert.That(bob.SplitMenuHeader,
            Is.EqualTo($"Отделить 1 попытку (с {time} и новее) в новую группу…"));
        Assert.That(zoe.CanSplit, Is.False);
        Assert.That(zoe.SplitMenuHeader, Is.EqualTo("Отделить в новую группу…"));
    }

    [Test]
    public async Task GapHint_ShowsForNewGroupClusterAndDismissSuppressesIt()
    {
        await using var fx = await CreateGapPanelAsync(singleLatecomer: false);

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Panel.ShowSplitGapHint);
        var time = fx.BobOpenedAt.ToLocalTime().ToString("HH:mm", CultureInfo.CurrentCulture);
        Assert.That(fx.Host.Panel.SplitGapHintText,
            Is.EqualTo($"Похоже, с {time} началась новая группа (2 попытки)."));

        fx.Host.Panel.DismissSplitGapHintCommand.Execute(null);
        Assert.That(fx.Host.Panel.ShowSplitGapHint, Is.False);

        fx.Host.Panel.ApplyRowRunActions();
        Assert.That(fx.Host.Panel.ShowSplitGapHint, Is.False);
    }

    [Test]
    public async Task GapHint_SingleLatecomer_StaysHidden()
    {
        await using var fx = await CreateGapPanelAsync(singleLatecomer: true);

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Panel.Attempts.Count == 3);
        fx.Host.Panel.ApplyRowRunActions();

        Assert.That(fx.Host.Panel.ShowSplitGapHint, Is.False);
    }

    [Test]
    public async Task SetActiveRunCommand_CallsServiceAndClearsArchivedBanner()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        var nowActiveFirst = fx.FirstRun with { IsActive = true };
        var nowArchivedActive = fx.ActiveRun with { IsActive = false };
        fx.Host.Runs.Seed(fx.Quiz.Id,
            new QuizRunsOverview([nowActiveFirst, nowArchivedActive], T0));

        await fx.Host.Panel.SetActiveRunCommand.ExecuteAsync(fx.FirstRun.Id);

        await AttemptsPanelTestHost.WaitForAsync(() =>
            fx.Host.Panel.RunsController.ActiveRun?.Id == fx.FirstRun.Id);
        Assert.That(fx.Host.Runs.SetActiveCalls, Does.Contain(fx.FirstRun.Id));
        Assert.That(fx.Host.Panel.RunsController.SelectedRunId, Is.EqualTo(fx.FirstRun.Id));
        Assert.That(fx.Host.Panel.RunsController.IsViewingArchivedRun, Is.False);
    }

    [Test]
    public async Task SelectActiveRunCommand_ReturnsFromArchivedGroup()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        fx.Host.Panel.SelectRunByIdCommand.Execute(fx.FirstRun.Id);
        await AttemptsPanelTestHost.WaitForAsync(() =>
            fx.Host.Panel.RunsController.IsViewingArchivedRun);

        fx.Host.Panel.SelectActiveRunCommand.Execute(null);

        await AttemptsPanelTestHost.WaitForAsync(() =>
            fx.Host.Panel.RunsController.SelectedRunId == fx.ActiveRun.Id);
        Assert.That(fx.Host.Panel.RunsController.IsViewingArchivedRun, Is.False);
    }

    [Test]
    public async Task GapHint_21AttemptsAfterGap_UsesNominativeWord()
    {
        await using var fx = await CreateGapPanelAsync(singleLatecomer: false, attemptsAfterGap: 21);

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Panel.ShowSplitGapHint);

        Assert.That(fx.Host.Panel.SplitGapHintText, Does.Contain("(21 попытка)"));
        Assert.That(fx.Host.Panel.SplitGapHintText, Does.Not.Contain("(21 попытку)"));
    }

    [Test]
    public async Task RenameRun_ExplicitUnselectedRun_TargetsThatRun()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        fx.Host.Panel.PromptRunNameAsync = (_, _, _, _, _, _) =>
            Task.FromResult<string?>("5 «А» (2 гр.)");

        await fx.Host.Panel.RenameRunCommand.ExecuteAsync(fx.FirstRun.Id);

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Runs.RenameCalls.Count == 1);
        Assert.That(fx.Host.Runs.RenameCalls[0].RunId, Is.EqualTo(fx.FirstRun.Id));
    }

    [Test]
    public async Task DeleteRun_ExplicitUnselectedRun_TargetsThatRun()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        var confirmed = false;
        fx.Host.Panel.ConfirmAsync = (_, _) =>
        {
            confirmed = true;
            return Task.FromResult(true);
        };

        await fx.Host.Panel.DeleteRunCommand.ExecuteAsync(fx.FirstRun.Id);

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Runs.DeleteCalls.Count == 1);
        Assert.That(confirmed, Is.True);
        Assert.That(fx.Host.Runs.DeleteCalls[0], Is.EqualTo(fx.FirstRun.Id));
    }

    [Test]
    public async Task RunCommands_StaleExplicitRunId_NoOpInsteadOfSelectedFallback()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        var promptCalled = false;
        var confirmCalled = false;
        fx.Host.Panel.PromptRunNameAsync = (_, _, _, _, _, _) =>
        {
            promptCalled = true;
            return Task.FromResult<string?>("X");
        };
        fx.Host.Panel.ConfirmAsync = (_, _) =>
        {
            confirmCalled = true;
            return Task.FromResult(true);
        };
        var staleId = Guid.NewGuid();

        await fx.Host.Panel.RenameRunCommand.ExecuteAsync(staleId);
        await fx.Host.Panel.DeleteRunCommand.ExecuteAsync(staleId);
        await fx.Host.Panel.SetActiveRunCommand.ExecuteAsync(staleId);

        Assert.That(promptCalled, Is.False);
        Assert.That(confirmCalled, Is.False);
        Assert.That(fx.Host.Runs.RenameCalls, Is.Empty);
        Assert.That(fx.Host.Runs.DeleteCalls, Is.Empty);
        Assert.That(fx.Host.Runs.SetActiveCalls, Is.Empty);
    }

    private static QuizRunsController CreateController(
        Guid quizId,
        IReadOnlyList<QuizRunSummary> runs)
    {
        var controller = new QuizRunsController();
        controller.AttachCommands(new RelayCommand<Guid?>(_ => { }));
        controller.ApplyOverview(quizId, new QuizRunsOverview(runs, T0));
        return controller;
    }

    private static QuizRunSummary Run(Guid quizId, string name, bool active, int attempts) =>
        new(Guid.NewGuid(), quizId, name, T0, active, attempts, 0, T0);

    private static QuizAttemptRowViewModel Row(string fullName, Guid runId, DateTimeOffset openedAt) =>
        new(new QuizAttemptSummary(
            Guid.NewGuid(),
            fullName,
            Domain.Attempts.QuizAttemptStatus.Opened,
            openedAt,
            SubmittedAt: null,
            Correct: null,
            Total: null,
            null,
            null,
            null,
            null,
            null,
            runId));

    private sealed class PanelFixture(
        AttemptsPanelTestHost host,
        QuizContent quiz,
        QuizRunSummary firstRun,
        QuizRunSummary activeRun,
        DateTimeOffset bobOpenedAt = default) : IAsyncDisposable
    {
        public AttemptsPanelTestHost Host { get; } = host;

        public QuizContent Quiz { get; } = quiz;

        public QuizRunSummary FirstRun { get; } = firstRun;

        public QuizRunSummary ActiveRun { get; } = activeRun;

        public DateTimeOffset BobOpenedAt { get; } = bobOpenedAt;

        public async ValueTask DisposeAsync() => await Host.DisposeAsync();
    }

    private static async Task<PanelFixture> CreatePanelWithTwoRunsAsync()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("StripRunsQuiz");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);
        var firstRun = Run(quiz.Id, "5 «А»", active: false, attempts: 1);
        var activeRun = Run(quiz.Id, "5 «Б»", active: true, attempts: 2);
        host.Runs.Seed(quiz.Id, new QuizRunsOverview([firstRun, activeRun], T0));

        attempts.Seed(
            quiz.Id,
            FakeQuizAttemptService.Summary("Ann", T0, firstRun.Id),
            FakeQuizAttemptService.Summary("Zoe", T0.AddMinutes(1), activeRun.Id),
            FakeQuizAttemptService.Summary("Bob", T0.AddMinutes(2), activeRun.Id));

        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => host.Panel.Attempts.Count == 2);
        return new PanelFixture(host, quiz, firstRun, activeRun, T0.AddMinutes(2));
    }

    private static async Task<PanelFixture> CreateGapPanelAsync(
        bool singleLatecomer,
        int attemptsAfterGap = 2)
    {
        var quiz = QuizContentFixtures.EmptyQuiz("GapRunsQuiz");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);
        var firstRun = Run(quiz.Id, "5 «А»", active: false, attempts: 1);
        var activeRun = Run(quiz.Id, "5 «Б»", active: true, attempts: 1 + attemptsAfterGap);
        host.Runs.Seed(quiz.Id, new QuizRunsOverview([firstRun, activeRun], T0));

        var bobAt = singleLatecomer ? T0.AddMinutes(40) : T0.AddMinutes(30);
        var seeded = new List<QuizAttemptSummary>
        {
            FakeQuizAttemptService.Summary("Ann", T0, firstRun.Id),
            FakeQuizAttemptService.Summary("Zoe", T0, activeRun.Id),
        };
        if (singleLatecomer)
        {
            seeded.Add(FakeQuizAttemptService.Summary("Cara", T0.AddMinutes(1), activeRun.Id));
            seeded.Add(FakeQuizAttemptService.Summary("Bob", bobAt, activeRun.Id));
        }
        else
        {
            for (var i = 0; i < attemptsAfterGap; i++)
            {
                seeded.Add(FakeQuizAttemptService.Summary(
                    $"Студент {i + 1}", T0.AddMinutes(30 + i), activeRun.Id));
            }
        }

        attempts.Seed(quiz.Id, seeded.ToArray());

        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(
            () => host.Panel.Attempts.Count == 1 + attemptsAfterGap);
        return new PanelFixture(host, quiz, firstRun, activeRun, bobAt);
    }
}
