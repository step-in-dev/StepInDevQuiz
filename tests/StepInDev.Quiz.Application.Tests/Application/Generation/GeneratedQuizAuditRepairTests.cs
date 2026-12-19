using System.Text.Json;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class GeneratedQuizAuditRepairTests
{
    [Test]
    public async Task Generate_DuplicateOrderSteps_AuditorFixesInTwoCalls()
    {
        var quizJson = QuizJson(
            SingleChoiceQuestion("Which equals one half?", 1, "2/4", "1/3", "2/3"),
            OrderQuestion(
                "Put the loop steps in order so the program prints 0, 1, 2.",
                2,
                "`i = 0`",
                "`print(i)`",
                "`i = i + 1`",
                "`print(i)`"));
        var auditJson = FixedOrderAuditJson(
            2,
            "Put the loop steps in order so the program prints the count.",
            "`i = 0`",
            "`i = i + 1`",
            "`print(i)`");
        var client = new FakeLlmChatClient(quizJson, auditJson);
        var reported = new List<LlmToolActivity>();

        var generated = await new QuizGenerationService(client).Generate(
            Request("Loops", 2),
            Settings,
            toolProgress: new CollectingProgress(reported));

        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.ReasoningEffortsPerCall[0], Is.EqualTo(LlmReasoningEffort.Low));
        Assert.That(client.ReasoningEffortsPerCall[1], Is.EqualTo(LlmReasoningEffort.Medium));
        Assert.That(
            reported.Select(activity => activity.DisplayText),
            Is.EqualTo(CheckingQuestionsStatusOnly));
        var items = AuditItems(client.UserPrompts[1]);
        Assert.That(items, Has.Count.EqualTo(2));
        Assert.That(items[0].TryGetProperty("validationError", out _), Is.False);
        Assert.That(
            items[1].GetProperty("validationError").GetString(),
            Does.Contain("повторяется текст варианта"));
        Assert.That(items[1].GetProperty("number").GetInt32(), Is.EqualTo(2));
        Assert.That(items[1].GetProperty("type").GetString(), Is.EqualTo("order"));
        Assert.That(generated.Questions, Has.Count.EqualTo(2));
        Assert.That(generated.Questions[1].Type, Is.EqualTo(QuestionType.Order));
        Assert.That(generated.Questions[1].Points, Is.EqualTo(2));
        Assert.That(
            generated.Questions[1].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["`i = 0`", "`i = i + 1`", "`print(i)`"]));
    }

    [Test]
    public async Task Generate_MultipleInvalidQuestions_BothFixedInOneAuditCall()
    {
        var quizJson = QuizJson(
            SingleChoiceQuestion("Capital of France?", 1, "Paris", "paris", "Lyon"),
            OpenTextQuestion("Write one half as a decimal.", 2, "0.5"),
            OrderQuestion("Put these lines in order.", 3, "`x = 1`", "`print(x)`", "`print(x)`"));
        const string auditJson = """{"results":[{"number":1,"ok":false,"reason":"Duplicate choice.","prompt":"Capital of France?","choices":[{"text":"Paris","isCorrect":true},{"text":"Lyon","isCorrect":false},{"text":"Marseille","isCorrect":false}]},{"number":3,"ok":false,"reason":"Duplicate step.","prompt":"Put these lines in order so the program prints the value.","choices":[{"text":"`x = 1`"},{"text":"`print(x)`"},{"text":"`x = x + 1`"}]}]}""";
        var client = new FakeLlmChatClient(quizJson, auditJson);

        var generated = await new QuizGenerationService(client).Generate(Request("Mixed", 3), Settings);

        Assert.That(client.CallCount, Is.EqualTo(2));
        var items = AuditItems(client.UserPrompts[1]);
        Assert.That(items, Has.Count.EqualTo(3));
        Assert.That(items[0].TryGetProperty("validationError", out _), Is.True);
        Assert.That(items[1].TryGetProperty("validationError", out _), Is.False);
        Assert.That(items[2].TryGetProperty("validationError", out _), Is.True);
        Assert.That(generated.Questions, Has.Count.EqualTo(3));
        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["Paris", "Lyon", "Marseille"]));
        Assert.That(generated.Questions[1].AcceptedAnswer, Is.EqualTo("0.5"));
        Assert.That(
            generated.Questions[2].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["`x = 1`", "`print(x)`", "`x = x + 1`"]));
    }

    [Test]
    public async Task Generate_UnfixableQuestion_AuditorOkTrue_DropsQuestion()
    {
        var client = new FakeLlmChatClient(ValidPlusDuplicateQuizJson(), OkAuditJson(1, 2));

        var generated = await new QuizGenerationService(client).Generate(Request("Capitals", 2), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Which equals one half?"));
        Assert.That(client.CallCount, Is.EqualTo(2));
        var items = AuditItems(client.UserPrompts[1]);
        Assert.That(items[1].TryGetProperty("validationError", out _), Is.True);
    }

    [Test]
    public async Task Generate_UnfixableQuestion_InvalidRewrite_DropsQuestion()
    {
        var auditJson = AuditSingleChoiceRewrite(2, "Pick one", "Paris", "paris", "Lyon");
        var client = new FakeLlmChatClient(ValidPlusDuplicateQuizJson(), auditJson);

        var generated = await new QuizGenerationService(client).Generate(Request("Capitals", 2), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Which equals one half?"));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task Generate_UnfixableQuestion_AuditThrows_DropsQuestion()
    {
        var client = new FakeLlmChatClient(ValidPlusDuplicateQuizJson())
        {
            ExceptionOnCall = new InvalidOperationException("provider down"),
            ExceptionAtCallNumbers = [2]
        };

        var generated = await new QuizGenerationService(client).Generate(Request("Capitals", 2), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Which equals one half?"));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public void Generate_SingleInvalidQuestion_AuditorOkTrue_ThrowsValidationError()
    {
        var quizJson = QuizJson(SingleChoiceQuestion("Pick one", 1, "Paris", "paris", "Lyon"));
        var client = new FakeLlmChatClient(quizJson, OkAuditJson(1));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            new QuizGenerationService(client).Generate(Request("Capitals", 1), Settings));

        Assert.That(ex!.Message, Does.Contain("повторяется текст варианта"));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.UserPrompts[1], Does.Contain("\"validationError\""));
    }

    [Test]
    public async Task Generate_OverCapOpenText_AuditorFixes_Survives()
    {
        var quizJson = QuizJson(OpenTextQuestion("Name the colors of the flag.", 1, "one two three"));
        var auditJson = FixedOpenTextAuditJson(1, "Write the number of colors as one word.", "one");
        var client = new FakeLlmChatClient(quizJson, auditJson);

        var generated = await new QuizGenerationService(client).Generate(
            Request("Colors", 1, QuizGenerationQuestionTypes.OpenText),
            Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].AcceptedAnswer, Is.EqualTo("one"));
        var items = AuditItems(client.UserPrompts[1]);
        Assert.That(
            items[0].GetProperty("validationError").GetString(),
            Does.Contain("не больше двух токенов"));
    }

    [Test]
    public async Task Generate_OverCapOpenText_Unfixed_DroppedValidSurvives()
    {
        var quizJson = QuizJson(
            SingleChoiceQuestion("Which equals one half?", 1, "2/4", "1/3", "2/3"),
            OpenTextQuestion("Name the colors of the flag.", 2, "one two three"));
        var client = new FakeLlmChatClient(quizJson, OkAuditJson(1, 2));

        var generated = await new QuizGenerationService(client).Generate(Request("Mixed", 2), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.SingleChoice));
    }

    [Test]
    public void Generate_AllOverCapOpenTextDropped_ThrowsOpenTextCapMessage()
    {
        var quizJson = QuizJson(OpenTextQuestion("Name the colors of the flag.", 1, "one two three"));
        var client = new FakeLlmChatClient(quizJson, OkAuditJson(1));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            new QuizGenerationService(client).Generate(
                Request("Colors", 1, QuizGenerationQuestionTypes.OpenText),
                Settings));

        Assert.That(ex!.Message, Does.Contain("Все открытые вопросы отброшены"));
        Assert.That(ex.Message, Does.Contain("не больше двух токенов"));
        Assert.That(ex.Message, Does.Contain("8 строк и 200 символов"));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task Generate_NullChoiceEntry_AuditorFixesQuestion()
    {
        const string quizJson = """{"title":"T","questions":[{"prompt":"Which equals one half?","type":"single-choice","points":1,"choices":[null,{"text":"1/3","isCorrect":false},{"text":"2/3","isCorrect":false}]}]}""";
        var auditJson = AuditSingleChoiceRewrite(1, "Which equals one half?", "2/4", "1/3", "2/3");
        var client = new FakeLlmChatClient(quizJson, auditJson);

        var generated = await new QuizGenerationService(client).Generate(Request("Fractions", 1), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(
            generated.Questions[0].Choices.Single(choice => choice.IsCorrect).Text,
            Is.EqualTo("2/4"));
        var items = AuditItems(client.UserPrompts[1]);
        Assert.That(
            items[0].GetProperty("validationError").GetString(),
            Does.Contain("нет текста"));
        var choices = items[0].GetProperty("choices");
        Assert.That(choices.GetArrayLength(), Is.EqualTo(3));
        Assert.That(choices[0].GetProperty("text").GetString(), Is.Empty);
        Assert.That(choices[1].GetProperty("text").GetString(), Is.EqualTo("1/3"));
    }

    [Test]
    public async Task Generate_NullQuestionEntry_DroppedValidSurvives()
    {
        var quizJson = QuizJson(
            SingleChoiceQuestion("Which equals one half?", 1, "2/4", "1/3", "2/3"),
            "null");
        var client = new FakeLlmChatClient(quizJson, OkAuditJson(1));

        var generated = await new QuizGenerationService(client).Generate(Request("Fractions", 2), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Which equals one half?"));
        var items = AuditItems(client.UserPrompts[1]);
        Assert.That(items, Has.Count.EqualTo(1));
        Assert.That(items[0].TryGetProperty("validationError", out _), Is.False);
    }

    [Test]
    public async Task Generate_SkippedUnknownTypeSlot_AuditNumbersMatchValidationError()
    {
        var quizJson = QuizJson(
            """{"prompt":"Is this true?","type":"true-false","choices":[]}""",
            SingleChoiceQuestion("Which equals one half?", 1, "2/4", "1/3", "2/3"),
            SingleChoiceQuestion("Pick one", 2, "Paris", "paris", "Lyon"));
        var auditJson = AuditSingleChoiceRewrite(3, "Pick one", "Paris", "Lyon", "Marseille");
        var client = new FakeLlmChatClient(quizJson, auditJson);

        var generated = await new QuizGenerationService(client).Generate(Request("Mixed", 3), Settings);

        var items = AuditItems(client.UserPrompts[1]);
        Assert.That(items, Has.Count.EqualTo(2));
        Assert.That(items[0].GetProperty("number").GetInt32(), Is.EqualTo(2));
        Assert.That(items[0].TryGetProperty("validationError", out _), Is.False);
        Assert.That(items[1].GetProperty("number").GetInt32(), Is.EqualTo(3));
        Assert.That(
            items[1].GetProperty("validationError").GetString(),
            Does.Contain("У вопроса 3"));
        Assert.That(generated.Questions, Has.Count.EqualTo(2));
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Which equals one half?"));
        Assert.That(
            generated.Questions[1].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["Paris", "Lyon", "Marseille"]));
    }

    [Test]
    public async Task Generate_NonNumberOpenText_AuditorOmitsRule_PreservesDraftNumericMode()
    {
        const string quizJson = """{"title":"T","questions":[{"prompt":"What is 6 + 6?","type":"open-text","openTextRule":{"mode":"numeric"},"acceptedAnswer":"12 см"}]}""";
        var auditJson = FixedOpenTextAuditJson(1, "What is 6 + 6?", "12");
        var client = new FakeLlmChatClient(quizJson, auditJson);

        var generated = await new QuizGenerationService(client).Generate(
            Request("Math", 1, QuizGenerationQuestionTypes.OpenText),
            Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].AcceptedAnswer, Is.EqualTo("12"));
        Assert.That(generated.Questions[0].OpenTextRule!.Mode, Is.EqualTo(OpenTextMode.Numeric));
        var items = AuditItems(client.UserPrompts[1]);
        Assert.That(
            items[0].GetProperty("validationError").GetString(),
            Does.Contain("должен быть числом"));
    }

    [Test]
    public async Task Generate_OpenTextWithNullChoice_ValidationErrorIsOpenTextChoicesError()
    {
        const string quizJson = """{"title":"T","questions":[{"prompt":"Capital of France?","type":"open-text","acceptedAnswer":"Paris","choices":[null]}]}""";
        var auditJson = FixedOpenTextAuditJson(1, "Capital of France?", "Paris");
        var client = new FakeLlmChatClient(quizJson, auditJson);

        var generated = await new QuizGenerationService(client).Generate(
            Request("Geography", 1, QuizGenerationQuestionTypes.OpenText),
            Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].AcceptedAnswer, Is.EqualTo("Paris"));
        var items = AuditItems(client.UserPrompts[1]);
        var validationError = items[0].GetProperty("validationError").GetString();
        Assert.That(validationError, Does.Contain("не должен содержать варианты"));
        Assert.That(validationError, Does.Not.Contain("нет текста"));
    }

    [Test]
    public async Task Generate_HigherPointInvalidFirst_AuditUsesDraftOrderThenSortsEasiestFirst()
    {
        var quizJson = QuizJson(
            SingleChoiceQuestion("Pick one", 3, "Paris", "paris", "Lyon"),
            SingleChoiceQuestion("Which equals one half?", 1, "2/4", "1/3", "2/3"));
        var auditJson = AuditSingleChoiceRewrite(1, "Pick one", "Paris", "Lyon", "Marseille");
        var client = new FakeLlmChatClient(quizJson, auditJson);

        var generated = await new QuizGenerationService(client).Generate(Request("Capitals", 2), Settings);

        var items = AuditItems(client.UserPrompts[1]);
        Assert.That(items[0].GetProperty("number").GetInt32(), Is.EqualTo(1));
        Assert.That(
            items[0].GetProperty("validationError").GetString(),
            Does.Contain("У вопроса 1"));
        Assert.That(items[1].GetProperty("number").GetInt32(), Is.EqualTo(2));
        Assert.That(items[1].TryGetProperty("validationError", out _), Is.False);
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Which equals one half?"));
        Assert.That(generated.Questions[0].Points, Is.EqualTo(1));
        Assert.That(generated.Questions[1].Prompt, Is.EqualTo("Pick one"));
        Assert.That(generated.Questions[1].Points, Is.EqualTo(3));
        Assert.That(
            generated.Questions[1].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["Paris", "Lyon", "Marseille"]));
    }

    [Test]
    public void BuildUserPrompt_Challenge_OrderStepsFourToFive()
    {
        var prompt = QuizGenerationService.BuildUserPrompt(
            "Loops",
            QuizGenerationDifficulty.Challenge,
            QuizGenerationQuestionTypes.All,
            5);

        Assert.That(prompt, Does.Contain("Order questions use 4–5 steps"));
        Assert.That(prompt, Does.Contain("never repeat or pad steps just to reach 5"));
        Assert.That(prompt, Does.Not.Contain("Order questions use 5 steps and"));
    }

    [Test]
    public void BuildSystemPrompt_MentionsValidationErrorAndStaysCompact()
    {
        var prompt = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);

        Assert.That(prompt, Does.Contain("\"validationError\""));
        Assert.That(prompt, Does.Contain("MUST return \"ok\": false"));
        Assert.That(prompt.Length, Is.LessThan(7_000));
    }

    [Test]
    public async Task Generate_DescriptiveMatchingPairs_RewritesToRealTerms()
    {
        const string quizJson = """
            {"title":"Functions","questions":[{"prompt":"Match each part.","type":"matching","points":1,"choices":[{"text":"пара круглых скобок после имени","match":"то, что ставится после имени"},{"text":"слово def","match":"то, с чего начинается описание"},{"text":"двоеточие в конце заголовка","match":"то, что ставится в конце заголовка"}]}]}
            """;
        const string auditJson = """
            {"results":[{"number":1,"ok":false,"reason":"Terms describe syntax position.","prompt":"Match each part of a function header.","choices":[{"text":"`()`","match":"заключают список параметров функции"},{"text":"`def`","match":"начинает описание функции"},{"text":"`:`","match":"открывает тело функции"}]}]}
            """;

        var generated = await new QuizGenerationService(new FakeLlmChatClient(quizJson, auditJson))
            .Generate(Request("Functions", 1, QuizGenerationQuestionTypes.Matching), Settings);

        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["`()`", "`def`", "`:`"]));
        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Match),
            Is.EqualTo((string[])["заключают список параметров функции", "начинает описание функции", "открывает тело функции"]));
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Match each part of a function header."));
        Assert.That(generated.Questions[0].Points, Is.EqualTo(1));
    }

    private static string ValidPlusDuplicateQuizJson() =>
        QuizJson(
            SingleChoiceQuestion("Which equals one half?", 1, "2/4", "1/3", "2/3"),
            SingleChoiceQuestion("Pick one", 2, "Paris", "paris", "Lyon"));

    private static List<JsonElement> AuditItems(string userPrompt)
    {
        const string marker = "Questions to audit:\n";
        var markerIndex = userPrompt.LastIndexOf(marker, StringComparison.Ordinal);
        var jsonStart = markerIndex >= 0
            ? markerIndex + marker.Length
            : userPrompt.IndexOf('[', StringComparison.Ordinal);
        Assert.That(jsonStart, Is.GreaterThanOrEqualTo(0));
        using var document = JsonDocument.Parse(userPrompt[jsonStart..]);
        return document.RootElement.EnumerateArray().Select(item => item.Clone()).ToList();
    }

    private static string QuizJson(params string[] questions) =>
        $$"""{"title":"T","questions":[{{string.Join(",", questions)}}]}""";

    private static string SingleChoiceQuestion(
        string prompt,
        int points,
        string correct,
        string wrong1,
        string wrong2) =>
        $$"""{"prompt":{{JsonSerializer.Serialize(prompt)}},"type":"single-choice","points":{{points}},"choices":[{"text":{{JsonSerializer.Serialize(correct)}},"isCorrect":true},{"text":{{JsonSerializer.Serialize(wrong1)}},"isCorrect":false},{"text":{{JsonSerializer.Serialize(wrong2)}},"isCorrect":false}]}""";

    private static string OrderQuestion(string prompt, int points, params string[] steps)
    {
        var choices = string.Join(
            ",",
            steps.Select(step => $"{{\"text\":{JsonSerializer.Serialize(step)}}}"));
        return $$"""{"prompt":{{JsonSerializer.Serialize(prompt)}},"type":"order","points":{{points}},"choices":[{{choices}}]}""";
    }

    private static string OpenTextQuestion(string prompt, int points, string answer) =>
        $$"""{"prompt":{{JsonSerializer.Serialize(prompt)}},"type":"open-text","points":{{points}},"acceptedAnswer":{{JsonSerializer.Serialize(answer)}}}""";

    private static string AuditSingleChoiceRewrite(
        int number,
        string prompt,
        string correct,
        string wrong1,
        string wrong2) =>
        $$"""{"results":[{"number":{{number}},"ok":false,"reason":"Fix the question.","prompt":{{JsonSerializer.Serialize(prompt)}},"choices":[{"text":{{JsonSerializer.Serialize(correct)}},"isCorrect":true},{"text":{{JsonSerializer.Serialize(wrong1)}},"isCorrect":false},{"text":{{JsonSerializer.Serialize(wrong2)}},"isCorrect":false}]}]}""";
}
