using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class GeneratedQuizAuditorContextTests
{
    [Test]
    public async Task CapturingLlmToolSession_CapturesSuccessfulReadFileOnly_DeduplicatesAndFairSharesBudget()
    {
        var inner = new StubToolSession();
        var session = new CapturingLlmToolSession(inner);

        Assert.That(session.FormatCapturedExcerpts(), Is.Null);

        inner.NextResult = "notes.md\nchapter.md";
        await session.ExecuteAsync("list_files", "{}", CancellationToken.None);
        inner.NextResult = "notes.md:1:1:for";
        await session.ExecuteAsync("grep", """{"pattern":"for"}""", CancellationToken.None);
        inner.NextResult = "File not found.";
        await session.ExecuteAsync("read_file", """{"path":"missing.md"}""", CancellationToken.None);
        inner.NextResult = "# empty.md lines 1\n(empty range)";
        await session.ExecuteAsync("read_file", """{"path":"empty.md"}""", CancellationToken.None);

        Assert.That(session.FormatCapturedExcerpts(), Is.Null);

        inner.NextResult = "# notes.md lines 1-2\nA line with (empty range) in the body\nMore";
        await session.ExecuteAsync("read_file", """{"path":"notes.md"}""", CancellationToken.None);

        Assert.That(session.FormatCapturedExcerpts(), Does.Contain("(empty range) in the body"));

        // 8 distinct reads: notes.md then oldest.md are evicted by MaxRecentReads = 6.
        inner.NextResult = "# oldest.md lines 1-1\nold exploratory text";
        await session.ExecuteAsync("read_file", """{"path":"oldest.md"}""", CancellationToken.None);
        // Duplicate of oldest must not consume an extra slot.
        await session.ExecuteAsync("read_file", """{"path":"oldest.md"}""", CancellationToken.None);

        var shortExcerpt = "# short.md lines 1-2\nShort rule\nSecond line";
        inner.NextResult = shortExcerpt;
        await session.ExecuteAsync("read_file", """{"path":"short.md"}""", CancellationToken.None);

        for (var i = 1; i <= 3; i++)
        {
            inner.NextResult = $"# mid{i}.md lines 1-1\nMid excerpt {i}";
            await session.ExecuteAsync("read_file", $$"""{"path":"mid{{i}}.md"}""", CancellationToken.None);
        }

        var longBody = string.Join('\n', Enumerable.Range(1, 300).Select(n => $"Line {n}: " + new string('x', 40)));
        inner.NextResult = "# long1.md lines 1-300\n" + longBody;
        await session.ExecuteAsync("read_file", """{"path":"long1.md"}""", CancellationToken.None);

        inner.NextResult = "# long2.md lines 1-300\n" + longBody.Replace('x', 'y');
        await session.ExecuteAsync("read_file", """{"path":"long2.md"}""", CancellationToken.None);

        var formatted = session.FormatCapturedExcerpts();
        Assert.That(formatted, Is.Not.Null);
        Assert.That(formatted!.Length, Is.LessThanOrEqualTo(CapturingLlmToolSession.MaxCapturedChars));
        Assert.That(formatted, Does.Not.Contain("notes.md"));
        Assert.That(formatted, Does.Not.Contain("oldest.md"));
        Assert.That(formatted, Does.Contain(shortExcerpt));
        Assert.That(formatted, Does.Contain("# mid1.md lines 1-1\nMid excerpt 1"));
        Assert.That(formatted, Does.Contain("# long1.md lines 1-300\n"));
        Assert.That(formatted, Does.Contain("# long2.md lines 1-300\n"));
        Assert.That(formatted, Does.Contain("… (truncated)"));
        Assert.That(
            formatted.IndexOf("# short.md", StringComparison.Ordinal),
            Is.LessThan(formatted.IndexOf("# long1.md", StringComparison.Ordinal)));
        Assert.That(
            formatted.IndexOf("# long1.md", StringComparison.Ordinal),
            Is.LessThan(formatted.IndexOf("# long2.md", StringComparison.Ordinal)));
    }

    [Test]
    public async Task CapturingLlmToolSession_PreferredPathsSurviveLaterReads()
    {
        var inner = new StubToolSession();
        var session = new CapturingLlmToolSession(inner);
        inner.NextResult = "# textbook.md lines 1-1\nPrimary textbook about fractions.";
        await session.ExecuteAsync("read_file", """{"path":"textbook.md"}""", CancellationToken.None);
        for (var i = 1; i <= 6; i++)
        {
            inner.NextResult = $"# other{i}.md lines 1-1\nOff-topic sibling {i}";
            await session.ExecuteAsync("read_file", $$"""{"path":"other{{i}}.md"}""", CancellationToken.None);
        }

        var filtered = session.FormatCapturedExcerpts(["textbook.md"], CapturingLlmToolSession.MaxDraftCapturedChars);
        Assert.That(filtered, Does.Contain("Primary textbook about fractions."));
        Assert.That(filtered, Does.Not.Contain("Off-topic sibling"));

        var recent = session.FormatCapturedExcerpts();
        Assert.That(recent, Does.Not.Contain("Primary textbook about fractions."));
        Assert.That(recent, Does.Contain("Off-topic sibling 6"));
    }

    [Test]
    public async Task CapturingLlmToolSession_DraftBudgetKeepsAFullTenThousandCharRead()
    {
        var inner = new StubToolSession();
        var session = new CapturingLlmToolSession(inner);
        var body = new string('я', 10_713);
        inner.NextResult = "# robot.txt lines 1-1\n" + body;
        await session.ExecuteAsync("read_file", """{"path":"robot.txt"}""", CancellationToken.None);

        var compact = session.FormatCapturedExcerpts();
        var draft = session.FormatCapturedExcerpts(preferredPaths: null, CapturingLlmToolSession.MaxDraftCapturedChars);
        Assert.That(compact, Does.Contain("… (truncated)"));
        Assert.That(draft, Does.Contain(body));
        Assert.That(draft!.Length, Is.LessThanOrEqualTo(CapturingLlmToolSession.MaxDraftCapturedChars));
    }

    [Test]
    public async Task CapturingLlmToolSession_PreferredPathsCollapsePagedReadsOfTheSameFile()
    {
        var inner = new StubToolSession();
        var session = new CapturingLlmToolSession(inner);
        var firstSlice = "# textbook.md lines 1-20\n" + new string('A', 800);
        var secondSlice = "# textbook.md lines 21-40\n" + new string('B', 800);
        inner.NextResult = firstSlice;
        await session.ExecuteAsync("read_file", """{"path":"textbook.md"}""", CancellationToken.None);
        inner.NextResult = secondSlice;
        await session.ExecuteAsync("read_file", """{"path":"textbook.md"}""", CancellationToken.None);
        inner.NextResult = "# other.md lines 1-1\nOff-topic sibling course.";
        await session.ExecuteAsync("read_file", """{"path":"other.md"}""", CancellationToken.None);

        var filtered = session.FormatCapturedExcerpts(["textbook.md"], maxChars: 1_000);
        Assert.That(filtered, Does.Contain(firstSlice));
        Assert.That(filtered, Does.Not.Contain(secondSlice));
        Assert.That(filtered, Does.Contain("… (truncated)"));
        Assert.That(filtered, Does.Not.Contain("Off-topic sibling course."));
    }

    [Test]
    public async Task CapturingLlmToolSession_PreferredPathsIgnoreLineCountSuffix()
    {
        var inner = new StubToolSession();
        var session = new CapturingLlmToolSession(inner);
        inner.NextResult = "# textbook.md lines 1-1\nPrimary textbook about fractions.";
        await session.ExecuteAsync("read_file", """{"path":"textbook.md"}""", CancellationToken.None);
        inner.NextResult = "# other.md lines 1-1\nOff-topic sibling course.";
        await session.ExecuteAsync("read_file", """{"path":"other.md"}""", CancellationToken.None);

        var filtered = session.FormatCapturedExcerpts(["textbook.md (387 lines)"]);
        Assert.That(filtered, Does.Contain("Primary textbook about fractions."));
        Assert.That(filtered, Does.Not.Contain("Off-topic sibling course."));
    }

    [Test]
    public async Task CapturingLlmToolSession_UnfilteredCollapsePagedReadsOfTheSameFile()
    {
        var inner = new StubToolSession();
        var session = new CapturingLlmToolSession(inner);
        var firstSlice = "# textbook.md lines 1-20\n" + new string('A', 800);
        var secondSlice = "# textbook.md lines 21-40\n" + new string('B', 800);
        inner.NextResult = firstSlice;
        await session.ExecuteAsync("read_file", """{"path":"textbook.md"}""", CancellationToken.None);
        inner.NextResult = secondSlice;
        await session.ExecuteAsync("read_file", """{"path":"textbook.md"}""", CancellationToken.None);

        var collapsed = session.FormatCapturedExcerpts(preferredPaths: null, maxChars: 1_000);
        Assert.That(collapsed, Does.Contain(firstSlice));
        Assert.That(collapsed, Does.Not.Contain(secondSlice));
        Assert.That(collapsed, Does.Contain("… (truncated)"));
    }

    [Test]
    public async Task CapturingLlmToolSession_CollapseKeepsMostRecentlyPagedFile()
    {
        var inner = new StubToolSession();
        var session = new CapturingLlmToolSession(inner);
        inner.NextResult = "# textbook.md lines 1-20\nFirst textbook page.";
        await session.ExecuteAsync("read_file", """{"path":"textbook.md"}""", CancellationToken.None);
        for (var index = 1; index <= CapturingLlmToolSession.MaxRecentReads; index++)
        {
            inner.NextResult = $"# other{index}.md lines 1-1\nSibling {index}.";
            await session.ExecuteAsync("read_file", $$"""{"path":"other{{index}}.md"}""", CancellationToken.None);
        }

        inner.NextResult = "# textbook.md lines 21-40\nLatest textbook page.";
        await session.ExecuteAsync("read_file", """{"path":"textbook.md"}""", CancellationToken.None);

        var excerpts = session.FormatCapturedExcerpts();
        Assert.That(excerpts, Does.Contain("First textbook page."));
        Assert.That(excerpts, Does.Contain("Latest textbook page."));
        Assert.That(excerpts, Does.Not.Contain("Sibling 1."));
    }

    [Test]
    public async Task CapturingLlmToolSession_PreferredPathsKeepFilenameContainingLinesWord()
    {
        var inner = new StubToolSession();
        var session = new CapturingLlmToolSession(inner);
        inner.NextResult = "# python lines guide.md lines 1-1\nGuide about lines.";
        await session.ExecuteAsync("read_file", """{"path":"python lines guide.md"}""", CancellationToken.None);
        inner.NextResult = "# other.md lines 1-1\nOff-topic sibling course.";
        await session.ExecuteAsync("read_file", """{"path":"other.md"}""", CancellationToken.None);

        var filtered = session.FormatCapturedExcerpts(["python lines guide.md"]);
        Assert.That(filtered, Does.Contain("Guide about lines."));
        Assert.That(filtered, Does.Not.Contain("Off-topic sibling course."));
    }

    [Test]
    public async Task CapturingLlmToolSession_TrimDoesNotSplitSurrogatePairs()
    {
        const string emoji = "\uD83D\uDE00";
        const string prefix = "# h\n";
        var keep = CapturingLlmToolSession.MaxCapturedChars - "\n… (truncated)".Length;
        var inner = new StubToolSession
        {
            NextResult = prefix + new string('x', keep - prefix.Length - 1) + emoji + new string('y', 200)
        };
        Assert.That(inner.NextResult[keep - 1], Is.EqualTo('\uD83D'));
        var session = new CapturingLlmToolSession(inner);

        await session.ExecuteAsync("read_file", """{"path":"huge.md"}""", CancellationToken.None);

        var formatted = session.FormatCapturedExcerpts();
        Assert.That(formatted, Is.Not.Null);
        Assert.That(formatted!.Length, Is.LessThanOrEqualTo(CapturingLlmToolSession.MaxCapturedChars));
        Assert.That(formatted, Does.Not.Contain('\uD83D'));
        Assert.That(formatted, Does.Contain("… (truncated)"));
    }

    [Test]
    public async Task Generate_PassesTopicPlanAndCapturedMaterialExcerptsToAuditor()
    {
        var tempDir = CreateTempFolder(("notes.md", "Цикл for повторяет тело.\nСчётчик i изменяется на каждом шаге.\n"));
        try
        {
            var client = new ToolReadingChatClient(
                "notes.md",
                SingleChoiceJson(),
                OkAuditJson(1));
            var service = new QuizGenerationService(client);

            await service.Generate(
                Request(
                    "Цикл for в Python",
                    1,
                    QuizGenerationQuestionTypes.SingleChoice,
                    [MaterialSelection.Folder(tempDir)]),
                Settings);

            Assert.That(client.UserPrompts, Has.Count.EqualTo(2));
            var auditPrompt = client.UserPrompts[1];
            Assert.That(auditPrompt, Does.Contain("Topic and focus:\nЦикл for в Python"));
            Assert.That(
                auditPrompt,
                Does.Contain("Question plan (intended form and focus; keep each item's current type from Questions to audit):"));
            Assert.That(PlanSection(auditPrompt), Does.Contain("1. Predict"));
            Assert.That(PlanSection(auditPrompt), Does.Not.Contain("single-choice"));
            Assert.That(auditPrompt, Does.Not.Contain("target:"));
            Assert.That(auditPrompt, Does.Contain("Materials excerpts read from teacher folder"));
            Assert.That(auditPrompt, Does.Contain("# notes.md lines 1-2"));
            Assert.That(auditPrompt, Does.Contain("Цикл for повторяет тело."));
            Assert.That(
                auditPrompt.IndexOf("# notes.md lines 1-2", StringComparison.Ordinal),
                Is.LessThan(auditPrompt.IndexOf("Questions to audit:\n", StringComparison.Ordinal)));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Test]
    public async Task GenerateAdditionalQuestions_PassesExistingContextAndPlanToAuditor()
    {
        const string existingPrompt = "Чему равна сумма углов треугольника?";
        var existing = new QuizContent(
            Guid.NewGuid(),
            "Геометрия",
            "AAAA2B",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            [new QuestionContent(Guid.NewGuid(), existingPrompt, QuestionType.OpenText, "180", [], 2)]);
        var client = new ToolReadingChatClient(
            null,
            """{"questions":[{"prompt":"Сколько сторон у пятиугольника?","type":"open-text","acceptedAnswer":"5","points":1}]}""",
            OkAuditJson(1));
        var service = new QuizGenerationService(client);

        await service.GenerateAdditionalQuestions(
            new QuizQuestionAdditionRequest(
                existing,
                "Многоугольники",
                1,
                QuizGenerationDifficulty.OnLevel,
                QuizGenerationQuestionTypes.OpenText),
            Settings);

        var auditPrompt = client.UserPrompts[1];
        Assert.That(auditPrompt, Does.Contain("Topic and focus:\nМногоугольники"));
        Assert.That(
            auditPrompt,
            Does.Contain("Question plan (intended form and focus; keep each item's current type from Questions to audit):"));
        Assert.That(PlanSection(auditPrompt), Does.Contain("1. Predict"));
        Assert.That(PlanSection(auditPrompt), Does.Not.Contain("open-text"));
        Assert.That(auditPrompt, Does.Not.Contain("target:"));
        Assert.That(auditPrompt, Does.Contain("Existing quiz context"));
        Assert.That(auditPrompt, Does.Contain("Existing quiz title: Геометрия"));
        Assert.That(auditPrompt, Does.Contain(existingPrompt));
        Assert.That(auditPrompt, Does.Not.Contain("[2 pts]"));
        Assert.That(auditPrompt, Does.Not.Contain("[2 pt]"));

        const string marker = "Questions to audit:\n";
        var auditedJson = auditPrompt[(auditPrompt.LastIndexOf(marker, StringComparison.Ordinal) + marker.Length)..];
        Assert.That(auditedJson, Does.Contain("Сколько сторон у пятиугольника?"));
        Assert.That(auditedJson, Does.Not.Contain(existingPrompt));
    }

    [Test]
    public async Task CreateVariant_PassesSourceTitleAndCapturedMaterialExcerptsToAuditor()
    {
        var tempDir = CreateTempFolder(("terms.md", "Оператор % вычисляет остаток от деления.\n"));
        try
        {
            var source = new QuizContent(
                Guid.NewGuid(),
                "Арифметика Python",
                "AAAA2B",
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                [new QuestionContent(Guid.NewGuid(), "Чему равно `7 % 3`?", QuestionType.OpenText, "1", [], 1)]);
            var client = new ToolReadingChatClient(
                "terms.md",
                """{"title":"Арифметика Python (вариант 2)","questions":[{"prompt":"Чему равно `8 % 3`?","type":"open-text","acceptedAnswer":"2"}]}""",
                OkAuditJson(1));

            await new QuizVariantService(client).CreateVariant(
                new QuizVariantRequest(source, [MaterialSelection.Folder(tempDir)]),
                Settings);

            var auditPrompt = client.UserPrompts[1];
            Assert.That(auditPrompt, Does.Contain("Topic and focus:\nАрифметика Python"));
            Assert.That(auditPrompt, Does.Contain("Materials excerpts read from teacher folder"));
            Assert.That(auditPrompt, Does.Contain("# terms.md lines 1-1"));
            Assert.That(auditPrompt, Does.Contain("Оператор % вычисляет остаток от деления."));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    private static string PlanSection(string auditPrompt)
    {
        const string heading =
            "Question plan (intended form and focus; keep each item's current type from Questions to audit):\n";
        var start = auditPrompt.IndexOf(heading, StringComparison.Ordinal);
        Assert.That(start, Is.GreaterThanOrEqualTo(0));
        start += heading.Length;
        var rest = auditPrompt[start..];
        var blank = rest.IndexOf("\n\n", StringComparison.Ordinal);
        Assert.That(blank, Is.GreaterThan(0));
        return rest[..blank];
    }

    private static string CreateTempFolder(params (string Name, string Content)[] files)
    {
        var dir = Path.Combine(Path.GetTempPath(), "stepindev-audit-ctx-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        foreach (var (name, content) in files)
        {
            File.WriteAllText(Path.Combine(dir, name), content);
        }

        return dir;
    }

    private sealed class StubToolSession : ILlmToolSession
    {
        public string NextResult { get; set; } = string.Empty;

        public IReadOnlyList<LlmToolDefinition> Tools { get; } = [];

        public Task<string> ExecuteAsync(
            string name,
            string argumentsJson,
            CancellationToken cancellationToken) =>
            Task.FromResult(NextResult);
    }

    private sealed class ToolReadingChatClient(string? fileToRead, params string[] responses) : ILlmChatClient
    {
        private readonly Queue<string> _responses = new(responses);

        public List<string> UserPrompts { get; } = [];

        public async Task<string> CompleteJsonAsync(
            string systemPrompt,
            string userPrompt,
            LlmSettings settings,
            LlmChatCallOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            UserPrompts.Add(userPrompt);
            if (fileToRead is not null && options?.Tools is { } tools)
            {
                await tools.ExecuteAsync(
                    "read_file",
                    $$"""{"path":"{{fileToRead}}"}""",
                    cancellationToken);
            }

            return _responses.Dequeue();
        }
    }
}
