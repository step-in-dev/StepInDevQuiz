using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class TypingAttemptServiceTests
{
    [Test]
    public async Task ControlText_IsExcludedFromCatalogAndDirectCatalogText()
    {
        var (texts, taking, _, _, catalog, _) = Create();
        var settings = await catalog.GetSettings();
        await catalog.UpdateSettings(new UpdateTypingCatalogSettingsRequest(
            EnableRu: true, EnableEn: false, EnableBe: false, ShowBuiltIn: false, ShowCustom: true));

        var practiceId = await texts.Create("Практика", TypingLanguage.Ru, "Кот сидит на окне.", null);
        var controlId = await texts.Create("Контроль", TypingLanguage.Ru, "Собака спит на ковре.", null);
        await texts.Update(controlId, "Контроль", TypingLanguage.Ru, "Собака спит на ковре.", TypingMode.Control, allowHints: false);

        var catalogDoc = await taking.GetStudentCatalog(settings.Code);
        var itemIds = catalogDoc.Sections.SelectMany(section => section.Items).Select(item => item.Id).ToList();

        Assert.That(itemIds, Does.Contain(practiceId.ToString()));
        Assert.That(itemIds, Does.Not.Contain(controlId.ToString()));

        var ex = Assert.ThrowsAsync<TypingTextNotFoundException>(
            () => taking.GetStudentCatalogText(settings.Code, controlId.ToString()));
        Assert.That(ex!.Message, Is.EqualTo($"Текст «{controlId}» не найден."));
    }

    [Test]
    public async Task ControlText_FullAttemptLifecycle_WithProgressSubmitAndConflict()
    {
        var (texts, taking, attempts, runs, _, _) = Create();
        var id = await texts.Create("Контрольная", TypingLanguage.Ru, "Привет, мир!", null);
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, "Привет, мир!", TypingMode.Control, allowHints: false);
        var text = await texts.GetById(id);

        var settings = await attempts.GetTakingSettings(text.Code);
        Assert.That(settings.Practice, Is.False);

        Assert.ThrowsAsync<QuizAttemptInvalidException>(() => taking.GetStudentText(text.Code));

        var created = await attempts.CreateAttempt(text.Code, new CreateAttemptRequest("Иванов Иван"), "10.0.0.10");
        var doc = await taking.GetStudentText(text.Code, created.AttemptId);
        Assert.That(doc.AllowHints, Is.False);

        await attempts.SaveProgress(text.Code, new TypingProgressRequest(created.AttemptId, 6, 12), "10.0.0.10");
        var submit = await attempts.Submit(
            text.Code,
            new TypingSubmitRequest(created.AttemptId, 15_000, 14, 12, 2, [",", "!"]),
            "10.0.0.10");

        Assert.Multiple(() =>
        {
            Assert.That(submit.Cpm, Is.EqualTo(48));
            Assert.That(submit.Accuracy, Is.EqualTo(85.7));
            Assert.That(submit.WeakChars, Is.EqualTo([",", "!"]));
        });

        Assert.ThrowsAsync<QuizAttemptConflictException>(() => taking.GetStudentText(text.Code, created.AttemptId));
        Assert.ThrowsAsync<QuizAttemptConflictException>(() =>
            attempts.Submit(text.Code, new TypingSubmitRequest(created.AttemptId, 15_000, 14, 12, 2), "10.0.0.10"));

        var list = await attempts.ListByTextId(id);
        Assert.That(list, Has.Count.EqualTo(1));
        Assert.That(list[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));

        var overview = await runs.ListByTextId(id);
        Assert.That(overview.Runs, Has.Count.EqualTo(1));
        Assert.That(overview.Runs[0].AttemptCount, Is.EqualTo(1));
    }

    [Test]
    public async Task PracticeAndBuiltInTexts_RejectAttemptCreation()
    {
        var (texts, _, attempts, _, _, builtIn) = Create();
        var practiceId = await texts.Create("Практика", TypingLanguage.Ru, "Кот сидит на окне.", null);
        var practice = await texts.GetById(practiceId);
        Assert.That(builtIn.TryGetById("be-warmup-01", out var warmup), Is.True);

        var practiceEx = Assert.ThrowsAsync<QuizAttemptInvalidException>(
            () => attempts.CreateAttempt(practice.Code, new CreateAttemptRequest("Иванов Иван")));
        Assert.That(practiceEx!.Message, Is.EqualTo("В режиме «Практика» результаты не собираются."));

        var builtInEx = Assert.ThrowsAsync<QuizAttemptInvalidException>(
            () => attempts.CreateAttempt(warmup.Code, new CreateAttemptRequest("Иванов Иван")));
        Assert.That(builtInEx!.Message, Is.EqualTo("Для встроенных текстов сбор результатов недоступен."));
    }

    [Test]
    public async Task TypingRunService_MoveAttemptsAndDeleteRunCascade()
    {
        var (texts, _, attempts, runs, _, _) = Create();
        var id = await texts.Create("Контрольная", TypingLanguage.Ru, "Текст для групп.", null);
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, "Текст для групп.", TypingMode.Control);
        var text = await texts.GetById(id);

        var first = await attempts.CreateAttempt(text.Code, new CreateAttemptRequest("Ученик 1"));
        var second = await attempts.CreateAttempt(text.Code, new CreateAttemptRequest("Ученик 2"));
        var run2 = await runs.StartNewRun(id, "8А");
        var moved = await runs.MoveAttempts([first.AttemptId], run2.Id);
        Assert.That(moved, Is.EqualTo(1));

        var movedToNew = await runs.MoveAttemptsToNewRun([second.AttemptId], "8Б");
        Assert.That(movedToNew.MovedCount, Is.EqualTo(1));
        Assert.That(movedToNew.NewRun.Name, Is.EqualTo("8Б"));

        await runs.DeleteRun(run2.Id);
        var remaining = await attempts.ListByTextId(id);
        Assert.That(remaining.Select(a => a.Id), Is.EqualTo([second.AttemptId]));
    }

    [Test]
    public async Task SaveProgress_WithNullIp_PreservesStoredIpAndHostName()
    {
        var (texts, _, attempts, _, _, _) = Create();
        var id = await texts.Create("Контрольная", TypingLanguage.Ru, "Привет, мир!", null);
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, "Привет, мир!", TypingMode.Control);
        var text = await texts.GetById(id);

        var created = await attempts.CreateAttempt(text.Code, new CreateAttemptRequest("Иванов Иван"), "10.0.0.10");
        var stored = await attempts.ListByTextId(id);
        Assert.That(stored[0].ClientIpAddress, Is.EqualTo("10.0.0.10"));

        await attempts.SaveProgress(text.Code, new TypingProgressRequest(created.AttemptId, 5, 12), clientIpAddress: null);
        var updated = await attempts.ListByTextId(id);
        Assert.Multiple(() =>
        {
            Assert.That(updated[0].TypedChars, Is.EqualTo(5));
            Assert.That(updated[0].ClientIpAddress, Is.EqualTo("10.0.0.10"));
        });
    }

    [Test]
    public async Task Submit_DeletedAttemptWithFullName_RecreatesAndClampsElapsedMs()
    {
        var (texts, _, attempts, _, _, _) = Create();
        var id = await texts.Create("Контрольная", TypingLanguage.Ru, "Привет, мир!", null);
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, "Привет, мир!", TypingMode.Control);
        var text = await texts.GetById(id);

        var created = await attempts.CreateAttempt(text.Code, new CreateAttemptRequest("Иванов Иван"), "10.0.0.10");
        await attempts.DeleteAttempt(created.AttemptId);

        var submit = await attempts.Submit(
            text.Code,
            new TypingSubmitRequest(
                created.AttemptId,
                ElapsedMs: TypingAttempt.MaxElapsedMs + 60_000,
                TotalKeystrokes: 12,
                CorrectKeystrokes: 12,
                ErrorCount: 0,
                FullName: "Иванов Иван"),
            "10.0.0.10");

        Assert.That(submit.ElapsedMs, Is.EqualTo(TypingAttempt.MaxElapsedMs));
        var list = await attempts.ListByTextId(id);
        Assert.Multiple(() =>
        {
            Assert.That(list, Has.Count.EqualTo(1));
            Assert.That(list[0].Id, Is.EqualTo(created.AttemptId));
            Assert.That(list[0].FullName, Is.EqualTo("Иванов Иван"));
            Assert.That(list[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        });
    }

    [Test]
    public async Task Submit_EmptyGuidAttemptId_ThrowsAttemptNotFoundEvenWithFullName()
    {
        var (texts, _, attempts, _, _, _) = Create();
        var id = await texts.Create("Контрольная", TypingLanguage.Ru, "Привет, мир!", null);
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, "Привет, мир!", TypingMode.Control);
        var text = await texts.GetById(id);

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            attempts.Submit(
                text.Code,
                new TypingSubmitRequest(Guid.Empty, 10_000, 12, 12, 0, FullName: "Иванов Иван")));
        Assert.That(ex!.Message, Is.EqualTo(AttemptIdList.AttemptNotFoundMessage));
        Assert.That(await attempts.ListByTextId(id), Is.Empty);
    }

    [Test]
    public async Task Submit_DeletedAttemptWithEmptyBody_RecreatesWithNullTotalChars()
    {
        var (texts, _, attempts, _, _, _) = Create();
        var id = await texts.Create("Контрольная", TypingLanguage.Ru, "Привет, мир!", null);
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, "Привет, мир!", TypingMode.Control);
        var text = await texts.GetById(id);
        var created = await attempts.CreateAttempt(text.Code, new CreateAttemptRequest("Иванов Иван"));
        await attempts.DeleteAttempt(created.AttemptId);
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, string.Empty, TypingMode.Control);

        var submit = await attempts.Submit(
            text.Code,
            new TypingSubmitRequest(created.AttemptId, 10_000, 12, 12, 0, FullName: "Иванов Иван"));

        Assert.That(submit.Cpm, Is.EqualTo(72));
        var stored = await attempts.ListByTextId(id);
        Assert.Multiple(() =>
        {
            Assert.That(stored, Has.Count.EqualTo(1));
            Assert.That(stored[0].TotalChars, Is.Null);
            Assert.That(stored[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        });
    }

    [Test]
    public async Task Submit_InconsistentKeystrokeCounts_ThrowsInvalidMetrics()
    {
        var (texts, _, attempts, _, _, _) = Create();
        var id = await texts.Create("Контрольная", TypingLanguage.Ru, "Привет, мир!", null);
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, "Привет, мир!", TypingMode.Control);
        var text = await texts.GetById(id);
        var created = await attempts.CreateAttempt(text.Code, new CreateAttemptRequest("Иванов Иван"));

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            attempts.Submit(
                text.Code,
                new TypingSubmitRequest(created.AttemptId, 10_000, TotalKeystrokes: 10, CorrectKeystrokes: 8, ErrorCount: 3)));
        Assert.That(ex!.Message, Is.EqualTo("Некорректные показатели печати."));
    }

    [Test]
    public async Task Submit_ConcurrentSubmitConflict_ThrowsQuizAttemptConflict()
    {
        var (texts, _, attempts, _, _, _, attemptRepo) = CreateWithRepo();
        var id = await texts.Create("Контрольная", TypingLanguage.Ru, "Привет, мир!", null);
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, "Привет, мир!", TypingMode.Control);
        var text = await texts.GetById(id);
        var created = await attempts.CreateAttempt(text.Code, new CreateAttemptRequest("Иванов Иван"));

        attemptRepo.FailNextTrySubmit = true;
        var ex = Assert.ThrowsAsync<QuizAttemptConflictException>(() =>
            attempts.Submit(text.Code, new TypingSubmitRequest(created.AttemptId, 10_000, 12, 12, 0)));
        Assert.That(ex!.Message, Is.EqualTo("Попытка уже отправлена."));
    }

    [Test]
    public async Task Submit_ConcurrentDeleteDuringSubmit_RecreatesInsteadOfConflict()
    {
        var (texts, _, attempts, _, _, _, attemptRepo) = CreateWithRepo();
        var id = await texts.Create("Контрольная", TypingLanguage.Ru, "Привет, мир!", null);
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, "Привет, мир!", TypingMode.Control);
        var text = await texts.GetById(id);
        var created = await attempts.CreateAttempt(text.Code, new CreateAttemptRequest("Иванов Иван"));

        attemptRepo.DeleteOnNextTrySubmit = true;
        var result = await attempts.Submit(
            text.Code,
            new TypingSubmitRequest(created.AttemptId, 10_000, 12, 12, 0, FullName: "Иванов Иван"));

        Assert.That(result.Cpm, Is.EqualTo(72));
        var stored = await attempts.ListByTextId(id);
        Assert.That(stored, Has.Count.EqualTo(1));
        Assert.That(stored[0].Id, Is.EqualTo(created.AttemptId));
        Assert.That(stored[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
    }

    [Test]
    public async Task Submit_AfterModeSwitchedToPractice_StillCompletesOpenedAttempt()
    {
        var (texts, _, attempts, _, _, _) = Create();
        var id = await texts.Create("Контрольная", TypingLanguage.Ru, "Привет, мир!", null);
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, "Привет, мир!", TypingMode.Control);
        var text = await texts.GetById(id);
        var created = await attempts.CreateAttempt(text.Code, new CreateAttemptRequest("Иванов Иван"));

        await texts.Update(id, "Контрольная", TypingLanguage.Ru, "Привет, мир!", TypingMode.Practice);
        var result = await attempts.Submit(
            text.Code,
            new TypingSubmitRequest(created.AttemptId, 10_000, 12, 12, 0, FullName: "Иванов Иван"));

        Assert.That(result.Cpm, Is.EqualTo(72));
        var stored = await attempts.ListByTextId(id);
        Assert.That(stored[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            attempts.Submit(
                text.Code,
                new TypingSubmitRequest(Guid.NewGuid(), 10_000, 12, 12, 0, FullName: "Иванов Иван")));
        Assert.That(ex!.Message, Is.EqualTo("В режиме «Практика» результаты не собираются."));
    }

    [Test]
    public async Task SaveProgress_OutOfOrderAndInvalidTotalChars_BehaveSafely()
    {
        var (texts, _, attempts, _, _, _) = Create();
        var id = await texts.Create("Контрольная", TypingLanguage.Ru, "Привет, мир!", null);
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, "Привет, мир!", TypingMode.Control);
        var text = await texts.GetById(id);
        var created = await attempts.CreateAttempt(text.Code, new CreateAttemptRequest("Иванов Иван"));

        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            attempts.SaveProgress(
                text.Code,
                new TypingProgressRequest(created.AttemptId, 1, TypingLimits.MaxBodyLength + 1)));
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            attempts.SaveProgress(
                text.Code,
                new TypingProgressRequest(created.AttemptId, 15, 20)));

        await attempts.SaveProgress(text.Code, new TypingProgressRequest(created.AttemptId, 8, 12));
        await attempts.SaveProgress(text.Code, new TypingProgressRequest(created.AttemptId, 3, 12));
        var stored = await attempts.ListByTextId(id);
        Assert.That(stored[0].TypedChars, Is.EqualTo(8));
    }

    [Test]
    public async Task Submit_ZeroOrExcessKeystrokes_ThrowsInvalidMetrics()
    {
        var (texts, _, attempts, _, _, _) = Create();
        var id = await texts.Create("Контрольная", TypingLanguage.Ru, "Привет, мир!", null);
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, "Привет, мир!", TypingMode.Control);
        var text = await texts.GetById(id);
        var created = await attempts.CreateAttempt(text.Code, new CreateAttemptRequest("Иванов Иван"));

        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            attempts.Submit(text.Code, new TypingSubmitRequest(created.AttemptId, 10_000, 0, 0, 0)));
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            attempts.Submit(text.Code, new TypingSubmitRequest(created.AttemptId, 10_000, 1, 0, 1)));
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            attempts.Submit(text.Code, new TypingSubmitRequest(created.AttemptId, 10_000, 15, 10, 2)));
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            attempts.Submit(text.Code, new TypingSubmitRequest(created.AttemptId, 10_000, 4000, 4000, 0)));
    }

    [Test]
    public async Task TextLengthenedAfterOpen_AllowsProgressAndSubmitPastOriginalLength()
    {
        var (texts, _, attempts, _, _, _) = Create();
        var id = await texts.Create("Контрольная", TypingLanguage.Ru, "Привет, мир!", null);
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, "Привет, мир!", TypingMode.Control);
        var text = await texts.GetById(id);
        var created = await attempts.CreateAttempt(text.Code, new CreateAttemptRequest("Иванов Иван"));

        const string longerBody = "Привет, мир! Это более длинный текст.";
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, longerBody, TypingMode.Control);

        await attempts.SaveProgress(
            text.Code,
            new TypingProgressRequest(created.AttemptId, 20, longerBody.Length));
        var progress = await attempts.ListByTextId(id);
        Assert.Multiple(() =>
        {
            Assert.That(progress[0].TypedChars, Is.EqualTo(20));
            Assert.That(progress[0].TotalChars, Is.EqualTo(longerBody.Length));
        });

        await attempts.Submit(
            text.Code,
            new TypingSubmitRequest(created.AttemptId, 15_000, longerBody.Length, longerBody.Length, 0));
        var submitted = await attempts.ListByTextId(id);
        Assert.Multiple(() =>
        {
            Assert.That(submitted[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
            Assert.That(submitted[0].TotalChars, Is.EqualTo(longerBody.Length));
            Assert.That(submitted[0].TypedChars, Is.EqualTo(longerBody.Length));
        });
    }

    [Test]
    public async Task CreateAttempt_OnNotReadyControlText_ThrowsNotReady()
    {
        var (texts, _, attempts, _, _, _) = Create();
        var id = await texts.Create("Короткий", TypingLanguage.Ru, "Мало", null);
        await texts.Update(id, "Короткий", TypingLanguage.Ru, "Мало", TypingMode.Control);
        var text = await texts.GetById(id);

        Assert.ThrowsAsync<TypingTextNotReadyException>(() =>
            attempts.CreateAttempt(text.Code, new CreateAttemptRequest("Иванов Иван")));
    }

    [Test]
    public async Task SaveProgress_ReturnsNeedsHostNameResolutionOnlyWhenMissingOrIpChanged()
    {
        var (texts, _, attempts, _, _, _, attemptRepo) = CreateWithRepo();
        var id = await texts.Create("Контрольная", TypingLanguage.Ru, "Привет, мир!", null);
        await texts.Update(id, "Контрольная", TypingLanguage.Ru, "Привет, мир!", TypingMode.Control);
        var text = await texts.GetById(id);
        var created = await attempts.CreateAttempt(text.Code, new CreateAttemptRequest("Иванов Иван"), "10.0.0.10");

        Assert.That(
            await attempts.SaveProgress(text.Code, new TypingProgressRequest(created.AttemptId, 3, 12), "10.0.0.10"),
            Is.True);
        Assert.That(
            await attempts.SaveProgress(text.Code, new TypingProgressRequest(created.AttemptId, 4, 12), clientIpAddress: null),
            Is.False);

        Assert.That(await attemptRepo.TryUpdateClientHostName(created.AttemptId, "10.0.0.10", "pc-10.local"), Is.True);
        Assert.That(
            await attempts.SaveProgress(text.Code, new TypingProgressRequest(created.AttemptId, 5, 12), "10.0.0.10"),
            Is.False);
        Assert.That(
            await attempts.SaveProgress(text.Code, new TypingProgressRequest(created.AttemptId, 6, 12), "10.0.0.20"),
            Is.True);

        // Short correctKeystrokes count against an unedited 12-char text is rejected.
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            attempts.Submit(text.Code, new TypingSubmitRequest(created.AttemptId, 10_000, 1, 1, 0)));
    }

    private static (
        TypingTextService Texts,
        TypingTakingService Taking,
        TypingAttemptService Attempts,
        TypingRunService Runs,
        TypingCatalogService Catalog,
        BuiltInTypingTexts BuiltIn) Create()
    {
        var (texts, taking, attempts, runs, catalog, builtIn, _) = CreateWithRepo();
        return (texts, taking, attempts, runs, catalog, builtIn);
    }

    private static (
        TypingTextService Texts,
        TypingTakingService Taking,
        TypingAttemptService Attempts,
        TypingRunService Runs,
        TypingCatalogService Catalog,
        BuiltInTypingTexts BuiltIn,
        FakeTypingAttemptRepository AttemptRepo) CreateWithRepo()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 12, 26, 9, 0, 0, TimeSpan.Zero));
        var textRepo = new FakeTypingTextRepository();
        var attemptRepo = new FakeTypingAttemptRepository();
        var runRepo = new FakeTypingRunRepository(attemptRepo);
        var builtIn = new BuiltInTypingTexts();
        var joinCodes = new JoinCodeService(
            new FakeJoinCodeRepository(new FakeQuizRepository(), new FakeCrosswordRepository(), textRepo),
            builtIn,
            new BuiltInCrosswords());
        var texts = new TypingTextService(textRepo, builtIn, time, joinCodes);
        var taking = new TypingTakingService(textRepo, attemptRepo, builtIn);
        var attempts = new TypingAttemptService(textRepo, attemptRepo, runRepo, builtIn, time);
        var runs = new TypingRunService(textRepo, runRepo, time);
        var catalog = new TypingCatalogService(textRepo, joinCodes, time);
        return (texts, taking, attempts, runs, catalog, builtIn, attemptRepo);
    }
}
