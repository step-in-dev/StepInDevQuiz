using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizVariantOpenTextTests
{
    [Test]
    public void BuildUserPrompt_SendsActiveOpenTextRuleFieldsOnly()
    {
        var slots = new List<(int Index, QuestionContent Question)>
        {
            (0, OpenText("Корень из 2?", "1.41", new OpenTextRule(
                OpenTextMode.Numeric,
                NumericTolerance: 0.01m,
                AdditionalAcceptedAnswers: ["1,414"]))),
            (1, OpenText("Что напечатает?", "1\n2", new OpenTextRule(OpenTextMode.ProgramOutput, IgnoreWhitespace: true))),
            (2, OpenText("Какое значение?", "True", new OpenTextRule(CaseSensitive: true))),
            (3, OpenText("Столица?", "Париж", new OpenTextRule(AdditionalAcceptedAnswers: ["Paris"]))),
            (4, OpenText("Столица?", "Рим", null))
        };

        var items = SourceItems(QuizVariantService.BuildUserPrompt("Title", slots, hasMaterials: false));

        var numeric = items[0].GetProperty("openTextRule");
        Assert.That(numeric.GetProperty("mode").GetString(), Is.EqualTo("numeric"));
        Assert.That(numeric.GetProperty("numericTolerance").GetDecimal(), Is.EqualTo(0.01m));
        Assert.That(numeric.TryGetProperty("caseSensitive", out _), Is.False);
        Assert.That(numeric.TryGetProperty("additionalAcceptedAnswers", out _), Is.False);

        var output = items[1].GetProperty("openTextRule");
        Assert.That(output.GetProperty("mode").GetString(), Is.EqualTo("program-output"));
        Assert.That(output.GetProperty("ignoreWhitespace").GetBoolean(), Is.True);
        Assert.That(items[1].GetProperty("acceptedAnswer").GetString(), Is.EqualTo("1\n2"));

        var caseSensitive = items[2].GetProperty("openTextRule");
        Assert.That(caseSensitive.GetProperty("mode").GetString(), Is.EqualTo("text"));
        Assert.That(caseSensitive.GetProperty("caseSensitive").GetBoolean(), Is.True);

        Assert.That(items[3].TryGetProperty("openTextRule", out _), Is.False);
        Assert.That(items[4].TryGetProperty("openTextRule", out _), Is.False);
    }

    [Test]
    public async Task CreateVariant_ProgramOutput_KeepsLinesIndentationAndRule()
    {
        var rule = new OpenTextRule(OpenTextMode.ProgramOutput, IgnoreWhitespace: true);
        var source = ReadyQuiz(OpenText("Что напечатает треугольник из 3 строк?", "  *\n **\n***", rule));
        var client = new FakeLlmChatClient(VariantJson("Что напечатает треугольник из 4 строк?", "   *\n  **\n ***\n****\n"), OkAuditJson(1));

        var result = await new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings);

        var question = result.Quiz.Questions.Single();
        Assert.That(question.AcceptedAnswer, Is.EqualTo("   *\n  **\n ***\n****"));
        Assert.That(question.OpenTextRule, Is.EqualTo(rule));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.SystemPrompts[0], Does.Contain("\"program-output\" needs the exact printed text"));
    }

    [Test]
    public async Task CreateVariant_LongTeacherProgramOutput_UsesSourceRelativeCap()
    {
        var sourceOutput = string.Join('\n', Enumerable.Range(1, 10));
        var variantOutput = string.Join('\n', Enumerable.Range(2, 11));
        var source = ReadyQuiz(OpenText("Что напечатает цикл от 1 до 10?", sourceOutput, new OpenTextRule(OpenTextMode.ProgramOutput)));
        var client = new FakeLlmChatClient(VariantJson("Что напечатает цикл от 2 до 12?", variantOutput), OkAuditJson(1));

        var result = await new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo(variantOutput));
    }

    [Test]
    public void CreateVariant_ProgramOutputPastSourceRelativeCap_Throws()
    {
        var source = ReadyQuiz(OpenText("Что напечатает?", "1\n2", new OpenTextRule(OpenTextMode.ProgramOutput)));
        var json = VariantJson("Что напечатает другой цикл?", string.Join('\n', Enumerable.Range(1, 9)));
        var client = new FakeLlmChatClient(json) { RepeatLastResponse = true };

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Is.EqualTo("У вопроса 1 вывод программы слишком длинный (не больше 8 строк и 200 символов)."));
    }

    [Test]
    public async Task CreateVariant_Numeric_RepairsNonNumberAndKeepsTolerance()
    {
        var rule = new OpenTextRule(OpenTextMode.Numeric, NumericTolerance: 0.01m, AdditionalAcceptedAnswers: ["1,414"]);
        var source = ReadyQuiz(OpenText("Корень из 2 с точностью до сотых?", "1.41", rule));
        var client = new FakeLlmChatClient(
            VariantJson("Корень из 3 с точностью до сотых?", "1.73 см"),
            FixedOpenTextAuditJson(1, "Корень из 3 с точностью до сотых?", "1,73"));

        var result = await new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings);

        var question = result.Quiz.Questions.Single();
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.UserPrompts[1], Does.Contain("\"validationError\""));
        Assert.That(client.UserPrompts[1], Does.Contain("У вопроса 1 верный ответ должен быть числом."));
        Assert.That(question.AcceptedAnswer, Is.EqualTo("1,73"));
        Assert.That(question.OpenTextRule, Is.EqualTo(new OpenTextRule(OpenTextMode.Numeric, NumericTolerance: 0.01m)));
    }

    [Test]
    public async Task CreateVariant_CaseSensitiveText_KeepsRuleAndIgnoresModelRule()
    {
        var source = ReadyQuiz(OpenText("Что вернёт `2 > 1`?", "True", new OpenTextRule(CaseSensitive: true)));
        const string json = """
            {
              "title": "Вариант",
              "questions": [
                {
                  "prompt": "Что вернёт `1 > 2`?",
                  "type": "open-text",
                  "openTextRule": { "mode": "program-output" },
                  "acceptedAnswer": "False"
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(json, OkAuditJson(1));

        var result = await new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("False"));
        Assert.That(result.Quiz.Questions[0].OpenTextRule, Is.EqualTo(new OpenTextRule(CaseSensitive: true)));
    }

    [Test]
    public void CreateVariant_CaseSensitiveText_StillRejectsLongAnswer()
    {
        var source = ReadyQuiz(OpenText("Что вернёт `2 > 1`?", "True", new OpenTextRule(CaseSensitive: true)));
        var client = new FakeLlmChatClient(VariantJson("Что вернёт `1 > 2`?", "это будет False")) { RepeatLastResponse = true };

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("не больше двух токенов"));
    }

    [Test]
    public void CreateVariant_DefaultTextSource_IgnoresModelProgramOutputRule()
    {
        var source = ReadyQuiz(OpenText("Чему равно 2+2?", "4", null));
        const string json = """
            {
              "title": "Вариант",
              "questions": [
                {
                  "prompt": "Что напечатает цикл?",
                  "type": "open-text",
                  "openTextRule": { "mode": "program-output" },
                  "acceptedAnswer": "1\n2\n3"
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(json) { RepeatLastResponse = true };

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("не больше двух токенов"));
    }

    private static List<JsonElement> SourceItems(string prompt)
    {
        var jsonStart = prompt.IndexOf('[', StringComparison.Ordinal);
        using var document = JsonDocument.Parse(prompt[jsonStart..]);
        return document.RootElement.EnumerateArray().Select(item => item.Clone()).ToList();
    }

    private static QuizContent ReadyQuiz(params QuestionContent[] questions) =>
        new(Guid.NewGuid(), "Вывод", "AAAA2B", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, questions);

    private static QuestionContent OpenText(string prompt, string answer, OpenTextRule? rule) =>
        new(Guid.NewGuid(), prompt, QuestionType.OpenText, answer, [], OpenTextRule: rule);

    private static string VariantJson(string prompt, string answer) =>
        $$"""
        {
          "title": "Вариант",
          "questions": [
            {
              "prompt": {{JsonSerializer.Serialize(prompt)}},
              "type": "open-text",
              "acceptedAnswer": {{JsonSerializer.Serialize(answer)}}
            }
          ]
        }
        """;
}
