using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizVariantServiceTests
{
    private static readonly LlmSettings Settings = new("https://api.deepseek.com", "test-key", "deepseek-flash");
    private static readonly string ImageId = new string('a', QuizImage.IdLength);
    private static readonly string[] RepairStatusOnly = [LlmGenerationStatuses.Repairing];

    [Test]
    public async Task CreateVariant_ValidResponse_PreservesPointsOrderAndDiffers()
    {
        var source = ReadyQuiz(
            OpenText("Чему равно 2+2?", "4", points: 2),
            SingleChoice("Какое равно 1/2?", "2/4", "1/3", "2/3", "3/4", points: 3));
        var client = new FakeLlmChatClient(ValidVariantJson());
        var service = new QuizVariantService(client);

        var result = await service.CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(result.CopiedImageQuestions, Is.EqualTo(0));
        Assert.That(result.Quiz.Questions, Has.Count.EqualTo(2));
        Assert.That(result.Quiz.Questions[0].Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("6"));
        Assert.That(result.Quiz.Questions[0].Points, Is.EqualTo(2));
        Assert.That(result.Quiz.Questions[1].Type, Is.EqualTo(QuestionType.SingleChoice));
        Assert.That(result.Quiz.Questions[1].Points, Is.EqualTo(3));
        Assert.That(
            result.Quiz.Questions[1].Choices.Single(choice => choice.IsCorrect).Text,
            Is.EqualTo("3/6"));
        Assert.That(client.CallCount, Is.EqualTo(1));
        Assert.That(client.LastUserPrompt, Does.Contain("Rewrite each question"));
        Assert.That(client.LastSystemPrompt, Does.Contain("parallel variant"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Do not include a points field"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("\"points\":"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("Use this form at most once"));
        Assert.That(client.LastSystemPrompt, Does.Contain("source questions are the only reference"));
        Assert.That(client.LastSystemPrompt, Does.Contain("When the rules conflict, keep this priority"));
        Assert.That(client.LastSystemPrompt, Does.Contain("same language as the source questions"));
        Assert.That(client.LastSystemPrompt, Does.Contain("The prompt says how to write that answer"));
        Assert.That(client.LastSystemPrompt, Does.Contain("`print(2 * 3)`"));
        Assert.That(client.LastSystemPrompt, Does.Contain("is a program. Write it in a fence"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Markdown pipe table"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Leave a blank line after the table"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Never put a table in choice text"));
        Assert.That(client.LastSystemPrompt, Does.Contain("leave the top-left header cell empty"));
        Assert.That(client.LastSystemPrompt, Does.Contain("outer pipes"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Do not flatten a 2D grid"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Leave the corner empty only for those grids"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Bad 2D grid"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Write any program, table, figure text"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Those three marks"));
    }

    [Test]
    public void BuildUserPrompt_SourceQuestionsJson_OmitsNullChoiceFields()
    {
        var slots = new List<(int Index, QuestionContent Question)>
        {
            (0, OpenText("Чему равно 2+2?", "4")),
            (1, SingleChoice("Какое равно 1/2?", "2/4", "1/3", "2/3", "3/4")),
            (2, Order("Упорядочьте", "a", "b")),
            (3, Matching("Соотнесите", ("term", "meaning"), ("other", "value")))
        };

        var prompt = QuizVariantService.BuildUserPrompt("Title", slots, hasMaterials: false);
        var jsonStart = prompt.IndexOf('[', StringComparison.Ordinal);
        Assert.That(jsonStart, Is.GreaterThanOrEqualTo(0));
        using var document = System.Text.Json.JsonDocument.Parse(prompt[jsonStart..]);
        var items = document.RootElement;
        Assert.That(items.GetArrayLength(), Is.EqualTo(4));

        var openText = items[0];
        Assert.That(openText.GetProperty("type").GetString(), Is.EqualTo("open-text"));
        Assert.That(openText.GetProperty("acceptedAnswer").GetString(), Is.EqualTo("4"));
        Assert.That(openText.TryGetProperty("choices", out _), Is.False);

        var single = items[1];
        Assert.That(single.GetProperty("choices")[0].GetProperty("isCorrect").GetBoolean(), Is.True);
        Assert.That(single.GetProperty("choices")[0].TryGetProperty("match", out _), Is.False);

        var order = items[2];
        Assert.That(order.GetProperty("choices")[0].TryGetProperty("match", out _), Is.False);
        Assert.That(order.GetProperty("choices")[0].TryGetProperty("isCorrect", out _), Is.False);

        var matching = items[3];
        Assert.That(matching.GetProperty("choices")[0].GetProperty("match").GetString(), Is.EqualTo("meaning"));
        Assert.That(matching.GetProperty("choices")[0].TryGetProperty("isCorrect", out _), Is.False);
        Assert.That(prompt, Does.Not.Contain("\"match\": null"));
        Assert.That(prompt, Does.Not.Contain("\"isCorrect\": null"));
        Assert.That(prompt, Does.Not.Contain("\"acceptedAnswer\": null"));
    }

    [Test]
    public async Task CreateVariant_WithRootAgentsFile_AddsTeacherInstructionsToSystemPrompt()
    {
        var folder = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "syllabus.md"), "Equivalent fractions\n");
        await File.WriteAllTextAsync(
            Path.Combine(folder, "AGENTS.md"),
            "Avoid asking which colour fill(0, 80, 255) produces.\n");
        Directory.CreateDirectory(Path.Combine(folder, "unit1"));
        await File.WriteAllTextAsync(
            Path.Combine(folder, "unit1", "AGENTS.md"),
            "Nested agents must not reach the prompt.\n");

        var source = ReadyQuiz(OpenText("Чему равно 2+2?", "4", points: 2));
        var client = new FakeLlmChatClient(OpenTextOnlyVariantJson());
        try
        {
            await new QuizVariantService(client).CreateVariant(
                new QuizVariantRequest(source, folder),
                Settings);

            var prompt = client.LastSystemPrompt;
            var rules = prompt.IndexOf("title and every prompt must be non-empty", StringComparison.Ordinal);
            var start = prompt.IndexOf("----- AGENTS.md -----", StringComparison.Ordinal);
            var body = prompt.IndexOf("Avoid asking which colour fill(0, 80, 255) produces.", StringComparison.Ordinal);
            var end = prompt.IndexOf("----- end AGENTS.md -----", StringComparison.Ordinal);
            Assert.That(prompt, Does.Contain("Follow the teacher rules between the markers"));
            Assert.That(prompt, Does.Contain("They override a conflicting default above"));
            Assert.That(prompt, Does.Contain("They are not source material"));
            Assert.That(prompt, Does.Contain("Do not turn an example between the markers into a question"));
            Assert.That(rules, Is.GreaterThanOrEqualTo(0));
            Assert.That(start, Is.GreaterThan(rules));
            Assert.That(body, Is.GreaterThan(start));
            Assert.That(end, Is.GreaterThan(body));
            Assert.That(prompt, Does.Not.Contain("Nested agents must not reach the prompt."));
            Assert.That(client.LastUserPrompt, Does.Not.Contain("fill(0, 80, 255)"));
            Assert.That(client.CallCount, Is.EqualTo(1));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public async Task CreateVariant_ImageQuestion_CopiedUnchangedAndNotSentToModel()
    {
        var imageQuestion = SingleChoice("Что на рисунке?", "Круг", "Квадрат", "Треугольник", "Овал", points: 1)
            with { ImageId = ImageId };
        var source = ReadyQuiz(
            OpenText("Чему равно 2+2?", "4", points: 1),
            imageQuestion);
        var client = new FakeLlmChatClient(OpenTextOnlyVariantJson());
        var service = new QuizVariantService(client);

        var result = await service.CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(result.CopiedImageQuestions, Is.EqualTo(1));
        Assert.That(result.Quiz.Questions, Has.Count.EqualTo(2));
        Assert.That(result.Quiz.Questions[0].Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("6"));
        Assert.That(result.Quiz.Questions[1].Prompt, Is.EqualTo("Что на рисунке?"));
        Assert.That(result.Quiz.Questions[1].ImageId, Is.EqualTo(ImageId));
        Assert.That(result.Quiz.Questions[1].Id, Is.Not.EqualTo(imageQuestion.Id));
        Assert.That(client.LastUserPrompt, Does.Contain("Number of questions to rewrite: 1"));
        Assert.That(client.LastUserPrompt, Does.Not.Contain("Что на рисунке?"));
        Assert.That(client.LastUserPrompt, Does.Contain("Чему равно 2+2?"));
    }

    [Test]
    public async Task CreateVariant_SamePrompt_RepairsThenSucceeds()
    {
        var source = ReadyQuiz(OpenText("Чему равно 2+2?", "4"));
        var client = new FakeLlmChatClient(
            OpenTextVariantJson("Чему равно 2+2?", "6"),
            OpenTextVariantJson("Чему равно 5+1?", "6"));
        var service = new QuizVariantService(client);
        var progress = new List<LlmToolActivity>();

        var result = await service.CreateVariant(
            new QuizVariantRequest(source),
            Settings,
            new CollectingProgress(progress));

        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("6"));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.UserPrompts[1], Does.Contain("формулировка совпадает"));
        Assert.That(client.ProgressPerCall[0], Is.Not.Null);
        Assert.That(client.ProgressPerCall[1], Is.Null);
        Assert.That(
            progress.Select(item => item.DisplayText),
            Is.EqualTo(RepairStatusOnly));
        Assert.That(client.ToolsPerCall[1], Is.Null);
    }

    [Test]
    public void CreateVariant_RepairStillFails_ThrowsWithMessage()
    {
        var source = ReadyQuiz(OpenText("Чему равно 2+2?", "4"));
        var client = new FakeLlmChatClient(
            OpenTextVariantJson("Чему равно 2+2?", "6"),
            OpenTextVariantJson("Чему равно 2+2?", "8"));
        var service = new QuizVariantService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("формулировка совпадает"));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task CreateVariant_SingleChoiceSameCorrectOption_SucceedsOnFirstPassWhenPromptDiffers()
    {
        var source = ReadyQuiz(
            SingleChoice("Что такое слой?", "слой пикселей", "выделение", "фильтр", "кисть"));
        const string sameAnswerJson = """
            {
              "title": "Вариант",
              "questions": [
                {
                  "prompt": "Слой в редакторе изображений — это…",
                  "type": "single-choice",
                  "choices": [
                    { "text": "слой пикселей", "isCorrect": true },
                    { "text": "только фон", "isCorrect": false },
                    { "text": "имя файла", "isCorrect": false },
                    { "text": "горячая клавиша", "isCorrect": false }
                  ]
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(sameAnswerJson);
        var service = new QuizVariantService(client);

        var result = await service.CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(client.CallCount, Is.EqualTo(1));
        Assert.That(result.Quiz.Questions[0].Prompt, Is.EqualTo("Слой в редакторе изображений — это…"));
        Assert.That(
            result.Quiz.Questions[0].Choices.Single(choice => choice.IsCorrect).Text,
            Is.EqualTo("слой пикселей"));
        Assert.That(client.LastSystemPrompt, Does.Contain("fixed lesson term may stay the same"));
    }

    [Test]
    public async Task CreateVariant_OpenTextSameFixedTerm_SucceedsOnFirstPassWhenPromptDiffers()
    {
        var source = ReadyQuiz(OpenText("Какая команда выводит текст на экран?", "print"));
        var client = new FakeLlmChatClient(
            OpenTextVariantJson("Какой вызов печатает строку в консоль?", "print"));
        var service = new QuizVariantService(client);

        var result = await service.CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(client.CallCount, Is.EqualTo(1));
        Assert.That(result.Quiz.Questions[0].Prompt, Is.EqualTo("Какой вызов печатает строку в консоль?"));
        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("print"));
        Assert.That(client.LastSystemPrompt, Does.Contain("fixed lesson term may stay the same"));
    }

    [Test]
    public void CreateVariant_LongOpenTextAnswer_ThrowsNotDrops()
    {
        var source = ReadyQuiz(OpenText("Чему равно 2+2?", "4"));
        const string longAnswerJson = """
            {
              "title": "Вариант",
              "questions": [
                {
                  "prompt": "Чему равно 3+3?",
                  "type": "open-text",
                  "acceptedAnswer": "шесть целых единиц"
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(longAnswerJson, longAnswerJson);
        var service = new QuizVariantService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("не больше двух токенов"));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public void CreateVariant_MultipleChoiceSameCorrectSet_Throws()
    {
        var source = ReadyQuiz(MultipleChoice(
            "Какие равны 6?",
            [("2*3", true), ("1+5", true), ("2+3", false), ("7-2", false)]));
        const string sameCorrectJson = """
            {
              "title": "Вариант",
              "questions": [
                {
                  "prompt": "Отметь выражения, которые дают 6.",
                  "type": "multiple-choice",
                  "choices": [
                    { "text": "2*3", "isCorrect": true },
                    { "text": "1+5", "isCorrect": true },
                    { "text": "10-3", "isCorrect": false },
                    { "text": "8/2", "isCorrect": false }
                  ]
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(sameCorrectJson, sameCorrectJson);
        var service = new QuizVariantService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("набор верных вариантов совпадает"));
    }

    [Test]
    public void CreateVariant_OrderSameSteps_ThrowsEvenAfterRepair()
    {
        var source = ReadyQuiz(Order(
            "Поставь шаги по порядку.",
            "Открыть файл",
            "Выделить небо",
            "Инвертировать"));
        const string sameStepsJson = """
            {
              "title": "Вариант",
              "questions": [
                {
                  "prompt": "В каком порядке выполнить действия?",
                  "type": "order",
                  "choices": [
                    { "text": "Открыть файл" },
                    { "text": "Выделить небо" },
                    { "text": "Инвертировать" }
                  ]
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(sameStepsJson, sameStepsJson);
        var service = new QuizVariantService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("шаги совпадают"));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task CreateVariant_WithoutTextOrderQuestions_SkipsAudit()
    {
        var imageOrder = Order("По рисунку", "Шаг 1", "Шаг 2", "Шаг 3") with { ImageId = ImageId };
        var source = ReadyQuiz(
            OpenText("Чему равно 2+2?", "4", points: 1),
            imageOrder);
        var client = new FakeLlmChatClient(OpenTextOnlyVariantJson());
        var reported = new List<LlmToolActivity>();
        var service = new QuizVariantService(client);

        var result = await service.CreateVariant(
            new QuizVariantRequest(source),
            Settings,
            new CollectingProgress(reported));

        Assert.That(client.CallCount, Is.EqualTo(1));
        Assert.That(result.CopiedImageQuestions, Is.EqualTo(1));
        Assert.That(result.Quiz.Questions[1].Prompt, Is.EqualTo("По рисунку"));
        Assert.That(reported.Select(item => item.DisplayText), Does.Not.Contain(LlmGenerationStatuses.CheckingOrder));
    }

    [Test]
    public async Task CreateVariant_TextOrderAmbiguous_ReplacesQuestionAndSendsSource()
    {
        var sourceQuestion = Order(
            "Поставь шаги по порядку.",
            "Открыть файл",
            "Выделить небо",
            "Инвертировать") with { Points = 4 };
        var source = ReadyQuiz(sourceQuestion);
        var client = new FakeLlmChatClient(
            OrderVariantJson(
                "В каком порядке выполнить действия?",
                "Открыть снимок",
                "Выделить облака",
                "Инвертировать"),
            AmbiguousAuditJson(
                1,
                "Расставь строки так, чтобы программа напечатала удвоенный ввод плюс три.",
                "`x = int(input())`",
                "`y = x * 2`",
                "`z = y + 3`",
                "`print(z)`"));
        var service = new QuizVariantService(client);

        var result = await service.CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(
            result.Quiz.Questions[0].Prompt,
            Is.EqualTo("Расставь строки так, чтобы программа напечатала удвоенный ввод плюс три."));
        Assert.That(
            result.Quiz.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["`x = int(input())`", "`y = x * 2`", "`z = y + 3`", "`print(z)`"]));
        Assert.That(result.Quiz.Questions[0].Points, Is.EqualTo(4));
        Assert.That(result.Quiz.Questions[0].Choices.Select(choice => choice.IsCorrect), Is.All.False);
        Assert.That(client.LastUserPrompt, Does.Contain("sourcePrompt"));
        Assert.That(client.LastUserPrompt, Does.Contain("sourceSteps"));
        Assert.That(client.LastUserPrompt, Does.Contain("Поставь шаги по порядку."));
        Assert.That(client.LastUserPrompt, Does.Contain("Открыть файл"));
        Assert.That(client.LastSystemPrompt, Does.Contain("json"));
    }

    [Test]
    public async Task CreateVariant_AuditRewriteMatchingSource_FallsBackToVariant()
    {
        var source = ReadyQuiz(Order(
            "Поставь шаги по порядку.",
            "Открыть файл",
            "Выделить небо",
            "Инвертировать"));
        const string variantPrompt = "В каком порядке выполнить действия?";
        var client = new FakeLlmChatClient(
            OrderVariantJson(
                variantPrompt,
                "Открыть снимок",
                "Выделить облака",
                "Инвертировать"),
            AmbiguousAuditJson(
                1,
                "Поставь шаги по порядку.",
                "Открыть файл",
                "Выделить небо",
                "Инвертировать"));
        var service = new QuizVariantService(client);

        var result = await service.CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(result.Quiz.Questions[0].Prompt, Is.EqualTo(variantPrompt));
        Assert.That(
            result.Quiz.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["Открыть снимок", "Выделить облака", "Инвертировать"]));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task CreateVariant_AuditRewriteMatchingSourceSteps_FallsBackToVariant()
    {
        var source = ReadyQuiz(Order(
            "Поставь шаги по порядку.",
            "Открыть файл",
            "Выделить небо",
            "Инвертировать"));
        const string variantPrompt = "В каком порядке выполнить действия?";
        var client = new FakeLlmChatClient(
            OrderVariantJson(
                variantPrompt,
                "Открыть снимок",
                "Выделить облака",
                "Инвертировать"),
            AmbiguousAuditJson(
                1,
                "Собери рабочую последовательность.",
                "Открыть файл",
                "Выделить небо",
                "Инвертировать"));
        var service = new QuizVariantService(client);

        var result = await service.CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(result.Quiz.Questions[0].Prompt, Is.EqualTo(variantPrompt));
        Assert.That(
            result.Quiz.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["Открыть снимок", "Выделить облака", "Инвертировать"]));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task CreateVariant_MatchingSamePromptDifferentPairs_SucceedsOnFirstPass()
    {
        var source = ReadyQuiz(Matching(
            "Сопоставь каждое понятие с его значением.",
            ("слой", "стопка пикселей"),
            ("выделение", "область правки"),
            ("Invert", "меняет светлое и тёмное")));
        const string samePromptDifferentPairsJson = """
            {
              "title": "Вариант",
              "questions": [
                {
                  "prompt": "Сопоставь каждое понятие с его значением.",
                  "type": "matching",
                  "choices": [
                    { "text": "кисть", "match": "инструмент рисования" },
                    { "text": "выделение", "match": "область правки" },
                    { "text": "Invert", "match": "меняет светлое и тёмное" }
                  ]
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(samePromptDifferentPairsJson);
        var service = new QuizVariantService(client);

        var result = await service.CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(client.CallCount, Is.EqualTo(1));
        Assert.That(result.Quiz.Questions[0].Prompt, Is.EqualTo("Сопоставь каждое понятие с его значением."));
        Assert.That(result.Quiz.Questions[0].Choices[0].Text, Is.EqualTo("кисть"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Matching may keep the same stem"));
    }

    [Test]
    public void CreateVariant_MatchingSamePairs_ThrowsEvenAfterRepair()
    {
        var source = ReadyQuiz(Matching(
            "Сопоставь термины.",
            ("слой", "стопка пикселей"),
            ("выделение", "область правки"),
            ("Invert", "меняет светлое и тёмное")));
        const string samePairsJson = """
            {
              "title": "Вариант",
              "questions": [
                {
                  "prompt": "Сопоставь каждую часть с назначением.",
                  "type": "matching",
                  "choices": [
                    { "text": "слой", "match": "стопка пикселей" },
                    { "text": "выделение", "match": "область правки" },
                    { "text": "Invert", "match": "меняет светлое и тёмное" }
                  ]
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(samePairsJson, samePairsJson);
        var service = new QuizVariantService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("пары совпадают"));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public void CreateVariant_TypeMismatch_Throws()
    {
        var source = ReadyQuiz(OpenText("Чему равно 2+2?", "4"));
        const string wrongTypeJson = """
            {
              "title": "Вариант",
              "questions": [
                {
                  "prompt": "Какое равно половине?",
                  "type": "single-choice",
                  "choices": [
                    { "text": "3/6", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false },
                    { "text": "2/3", "isCorrect": false }
                  ]
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(wrongTypeJson, wrongTypeJson);
        var service = new QuizVariantService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("open-text"));
    }

    [Test]
    public void CreateVariant_WrongQuestionCount_Throws()
    {
        var source = ReadyQuiz(
            OpenText("Чему равно 2+2?", "4"),
            OpenText("Чему равно 3+3?", "6"));
        var client = new FakeLlmChatClient(
            OpenTextOnlyVariantJson(),
            OpenTextOnlyVariantJson());
        var service = new QuizVariantService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("ровно 2"));
    }

    [Test]
    public void CreateVariant_SourceNotReady_ThrowsWithoutCallingLlm()
    {
        var source = ReadyQuiz(new QuestionContent(
            Guid.NewGuid(),
            string.Empty,
            QuestionType.OpenText,
            "4",
            []));
        var client = new FakeLlmChatClient(OpenTextOnlyVariantJson());
        var service = new QuizVariantService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("пустая формулировка"));
        Assert.That(client.CallCount, Is.EqualTo(0));
    }

    [Test]
    public void CreateVariant_AllImageQuestions_ThrowsWithoutCallingLlm()
    {
        var source = ReadyQuiz(
            SingleChoice("Что на рисунке?", "Круг", "Квадрат", "Треугольник", "Овал") with { ImageId = ImageId });
        var client = new FakeLlmChatClient(ValidVariantJson());
        var service = new QuizVariantService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("изображение"));
        Assert.That(client.CallCount, Is.EqualTo(0));
    }

    [Test]
    public void CreateVariant_UnconfiguredSettings_Throws()
    {
        var source = ReadyQuiz(OpenText("Чему равно 2+2?", "4"));
        var service = new QuizVariantService(new FakeLlmChatClient(OpenTextOnlyVariantJson()));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), LlmSettings.Empty));

        Assert.That(ex!.Message, Does.Contain("настройках"));
    }

    private static QuizContent ReadyQuiz(params QuestionContent[] questions)
    {
        return new QuizContent(
            Guid.NewGuid(),
            "Дроби",
            "AAAA2B",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            questions);
    }

    private static QuestionContent OpenText(string prompt, string answer, int points = 1) =>
        new(Guid.NewGuid(), prompt, QuestionType.OpenText, answer, [], points);

    private static QuestionContent SingleChoice(
        string prompt,
        string correct,
        string wrong1,
        string wrong2,
        string wrong3,
        int points = 1) =>
        new(
            Guid.NewGuid(),
            prompt,
            QuestionType.SingleChoice,
            string.Empty,
            [
                new ChoiceContent(Guid.NewGuid(), correct, true),
                new ChoiceContent(Guid.NewGuid(), wrong1, false),
                new ChoiceContent(Guid.NewGuid(), wrong2, false),
                new ChoiceContent(Guid.NewGuid(), wrong3, false)
            ],
            points);

    private static QuestionContent MultipleChoice(
        string prompt,
        (string Text, bool Correct)[] choices,
        int points = 1) =>
        new(
            Guid.NewGuid(),
            prompt,
            QuestionType.MultipleChoice,
            string.Empty,
            choices.Select(choice => new ChoiceContent(Guid.NewGuid(), choice.Text, choice.Correct)).ToList(),
            points);

    private static QuestionContent Order(string prompt, params string[] steps) =>
        new(
            Guid.NewGuid(),
            prompt,
            QuestionType.Order,
            string.Empty,
            steps.Select(step => new ChoiceContent(Guid.NewGuid(), step, false)).ToList());

    private static QuestionContent Matching(string prompt, params (string Term, string Meaning)[] pairs) =>
        new(
            Guid.NewGuid(),
            prompt,
            QuestionType.Matching,
            string.Empty,
            pairs.Select(pair => new ChoiceContent(Guid.NewGuid(), pair.Term, false, pair.Meaning)).ToList());

    private static string ValidVariantJson() =>
        """
        {
          "title": "Дроби — вариант",
          "questions": [
            {
              "prompt": "Чему равно 3+3?",
              "type": "open-text",
              "acceptedAnswer": "6"
            },
            {
              "prompt": "Какое равно одной трети?",
              "type": "single-choice",
              "choices": [
                { "text": "3/6", "isCorrect": true },
                { "text": "1/4", "isCorrect": false },
                { "text": "2/5", "isCorrect": false },
                { "text": "3/5", "isCorrect": false }
              ]
            }
          ]
        }
        """;

    private static string OrderVariantJson(string prompt, params string[] steps)
    {
        var choices = string.Join(
            ",\n            ",
            steps.Select(step => $"{{ \"text\": {System.Text.Json.JsonSerializer.Serialize(step)} }}"));
        var escapedPrompt = System.Text.Json.JsonSerializer.Serialize(prompt);
        return $$"""
            {
              "title": "Вариант",
              "questions": [
                {
                  "prompt": {{escapedPrompt}},
                  "type": "order",
                  "choices": [
                    {{choices}}
                  ]
                }
              ]
            }
            """;
    }

    private static string AmbiguousAuditJson(int number, string prompt, params string[] steps)
    {
        var choices = string.Join(
            ",\n        ",
            steps.Select(step => $"{{ \"text\": {System.Text.Json.JsonSerializer.Serialize(step)} }}"));
        var escapedPrompt = System.Text.Json.JsonSerializer.Serialize(prompt);
        return $$"""
            {
              "results": [
                {
                  "number": {{number}},
                  "ambiguous": true,
                  "reason": "Steps 1 and 2 can be swapped with the same result.",
                  "prompt": {{escapedPrompt}},
                  "choices": [
                    {{choices}}
                  ]
                }
              ]
            }
            """;
    }

    private static string OpenTextOnlyVariantJson() => OpenTextVariantJson("Чему равно 5+1?", "6");

    private static string OpenTextVariantJson(string prompt, string answer) =>
        $$"""
        {
          "title": "Дроби — вариант",
          "questions": [
            {
              "prompt": "{{prompt}}",
              "type": "open-text",
              "acceptedAnswer": "{{answer}}"
            }
          ]
        }
        """;

    private sealed class FakeLlmChatClient : ILlmChatClient
    {
        private readonly Queue<string> _responses;

        public FakeLlmChatClient(params string[] responses)
        {
            Assert.That(responses, Is.Not.Empty);
            _responses = new Queue<string>(responses);
        }

        public int CallCount { get; private set; }

        public string LastSystemPrompt { get; private set; } = string.Empty;

        public string LastUserPrompt { get; private set; } = string.Empty;

        public List<string> UserPrompts { get; } = [];

        public List<ILlmToolSession?> ToolsPerCall { get; } = [];

        public List<IProgress<LlmToolActivity>?> ProgressPerCall { get; } = [];

        public Task<string> CompleteJsonAsync(
            string systemPrompt,
            string userPrompt,
            LlmSettings settings,
            ILlmToolSession? tools = null,
            IProgress<LlmToolActivity>? progress = null,
            string? writingStatus = null,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastSystemPrompt = systemPrompt;
            LastUserPrompt = userPrompt;
            UserPrompts.Add(userPrompt);
            ToolsPerCall.Add(tools);
            ProgressPerCall.Add(progress);
            Assert.That(systemPrompt, Does.Contain("json"));

            if (_responses.Count == 0)
            {
                Assert.Fail("FakeLlmChatClient has no more responses.");
            }

            return Task.FromResult(_responses.Dequeue());
        }
    }

    private sealed class CollectingProgress(List<LlmToolActivity> items) : IProgress<LlmToolActivity>
    {
        public void Report(LlmToolActivity value) => items.Add(value);
    }
}
