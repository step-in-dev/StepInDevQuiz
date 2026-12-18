using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizGenerationOpenTextTests
{
    private static readonly string[] TrueSynonyms = ["Истина"];

    [Test]
    public async Task Generate_NumericRule_KeepsBareNumberAndExactMatch()
    {
        var question = await GenerateSingle(OpenTextQuizJson("3.14", """{ "mode": "numeric" }"""));

        Assert.That(question.AcceptedAnswer, Is.EqualTo("3.14"));
        Assert.That(question.OpenTextRule, Is.EqualTo(new OpenTextRule(OpenTextMode.Numeric)));
    }

    [Test]
    public async Task Generate_NumericRule_KeepsPositiveToleranceAndDropsZero()
    {
        var withTolerance = await GenerateSingle(
            OpenTextQuizJson("1.41", """{ "mode": "numeric", "numericTolerance": 0.01 }"""));
        var withStringTolerance = await GenerateSingle(
            OpenTextQuizJson("1.41", """{ "mode": "numeric", "numericTolerance": "0.01" }"""));
        var withZero = await GenerateSingle(
            OpenTextQuizJson("4", """{ "mode": "number", "numericTolerance": 0 }"""));

        Assert.That(withTolerance.OpenTextRule!.NumericTolerance, Is.EqualTo(0.01m));
        Assert.That(withStringTolerance.OpenTextRule!.NumericTolerance, Is.EqualTo(0.01m));
        Assert.That(withZero.OpenTextRule!.Mode, Is.EqualTo(OpenTextMode.Numeric));
        Assert.That(withZero.OpenTextRule.NumericTolerance, Is.Null);
    }

    [Test]
    public void Generate_NumericRule_RejectsNegativeTolerance()
    {
        var client = new FakeLlmChatClient(
            OpenTextQuizJson("4", """{ "mode": "numeric", "numericTolerance": -1 }"""), OkAuditJson(1));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            new QuizGenerationService(client).Generate(Request("Math", 1, QuizGenerationQuestionTypes.OpenText), Settings));

        Assert.That(ex!.Message, Is.EqualTo("У вопроса 1 точность не может быть отрицательной."));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task Generate_NegativeTolerance_AuditorFixOmitsRule_KeepsNumericModeWithoutTolerance()
    {
        var client = new FakeLlmChatClient(
            OpenTextQuizJson("4", """{ "mode": "numeric", "numericTolerance": -1 }"""),
            FixedOpenTextAuditJson(1, "What is 2 + 2?", "4"));

        var generated = await new QuizGenerationService(client)
            .Generate(Request("Math", 1, QuizGenerationQuestionTypes.OpenText), Settings);

        Assert.That(client.UserPrompts[1], Does.Contain("\"mode\":\"numeric\""));
        Assert.That(client.UserPrompts[1], Does.Not.Contain("numericTolerance"));
        Assert.That(client.UserPrompts[1], Does.Contain("точность не может быть отрицательной"));
        Assert.That(generated.Questions[0].AcceptedAnswer, Is.EqualTo("4"));
        Assert.That(generated.Questions[0].OpenTextRule!.Mode, Is.EqualTo(OpenTextMode.Numeric));
        Assert.That(generated.Questions[0].OpenTextRule!.NumericTolerance, Is.Null);
    }

    [Test]
    public async Task Generate_NumericRule_NonNumber_AuditorFixes()
    {
        var client = new FakeLlmChatClient(
            OpenTextQuizJson("12 см", """{ "mode": "numeric" }"""),
            FixedOpenTextAuditJson(1, "What is the answer?", "12", """{ "mode": "numeric" }"""));

        var generated = await new QuizGenerationService(client)
            .Generate(Request("Math", 1, QuizGenerationQuestionTypes.OpenText), Settings);

        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.UserPrompts[1], Does.Contain("\"validationError\""));
        Assert.That(client.UserPrompts[1], Does.Contain("У вопроса 1 верный ответ должен быть числом."));
        Assert.That(generated.Questions[0].AcceptedAnswer, Is.EqualTo("12"));
        Assert.That(generated.Questions[0].OpenTextRule!.Mode, Is.EqualTo(OpenTextMode.Numeric));
    }

    [Test]
    public async Task Generate_ProgramOutputRule_KeepsLinesAndIndentation()
    {
        var question = await GenerateSingle(OpenTextQuizJson(
            "  *\n **\n***\n",
            """{ "mode": "program-output", "ignoreWhitespace": true, "caseSensitive": true }"""));

        Assert.That(question.AcceptedAnswer, Is.EqualTo("  *\n **\n***"));
        Assert.That(question.OpenTextRule, Is.EqualTo(new OpenTextRule(OpenTextMode.ProgramOutput, IgnoreWhitespace: true)));
    }

    [Test]
    public async Task Generate_ProgramOutputRule_AllowsManyTokensOnOneLine()
    {
        var question = await GenerateSingle(OpenTextQuizJson("1 2 3 4 5", """{ "mode": "output" }"""));

        Assert.That(question.AcceptedAnswer, Is.EqualTo("1 2 3 4 5"));
        Assert.That(question.OpenTextRule!.Mode, Is.EqualTo(OpenTextMode.ProgramOutput));
    }

    [TestCase(9, 1)]
    [TestCase(1, 201)]
    public async Task Generate_ProgramOutputOverCap_IsDropped(int lines, int lineLength)
    {
        var output = string.Join('\n', Enumerable.Repeat(new string('x', lineLength), lines));
        var json = $$"""
            {
              "title": "Mixed",
              "questions": [
                {
                  "prompt": "Which equals one half?",
                  "type": "single-choice",
                  "choices": [
                    { "text": "2/4", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false },
                    { "text": "2/3", "isCorrect": false }
                  ]
                },
                {
                  "prompt": "What does it print?",
                  "type": "open-text",
                  "openTextRule": { "mode": "program-output" },
                  "acceptedAnswer": {{JsonSerializer.Serialize(output)}}
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(json, OkAuditJson(1));

        var generated = await new QuizGenerationService(client).Generate(Request("Python", 2), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.SingleChoice));
    }

    [Test]
    public void Generate_EveryProgramOutputDropped_AuditorCannotFixThrows()
    {
        var output = string.Join('\n', Enumerable.Range(1, 9));
        var client = new FakeLlmChatClient(
            OpenTextQuizJson(output, """{ "mode": "program-output" }"""), OkAuditJson(1));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            new QuizGenerationService(client).Generate(Request("Python", 1, QuizGenerationQuestionTypes.OpenText), Settings));

        Assert.That(ex!.Message, Does.Contain("вывод программы — не больше 8 строк и 200 символов"));
        Assert.That(client.UserPrompts[1], Does.Contain("\"validationError\""));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task Generate_TextRule_KeepsCaseSensitivityAndDistinctSynonyms()
    {
        var question = await GenerateSingle(OpenTextQuizJson(
            "True",
            """
            {
              "mode": "text",
              "caseSensitive": true,
              "ignoreWhitespace": true,
              "numericTolerance": 0.5,
              "additionalAcceptedAnswers": ["Истина", "  ", "True", "Истина", "один два три"]
            }
            """));

        Assert.That(question.AcceptedAnswer, Is.EqualTo("True"));
        Assert.That(question.OpenTextRule!.Mode, Is.EqualTo(OpenTextMode.Text));
        Assert.That(question.OpenTextRule.CaseSensitive, Is.True);
        Assert.That(question.OpenTextRule.IgnoreWhitespace, Is.False);
        Assert.That(question.OpenTextRule.NumericTolerance, Is.Null);
        Assert.That(question.OpenTextRule.AdditionalAcceptedAnswers, Is.EqualTo(TrueSynonyms));
    }

    [Test]
    public async Task Generate_NumericRule_DropsEquivalentAndInvalidExtras()
    {
        var question = await GenerateSingle(OpenTextQuizJson(
            "0.5",
            """{ "mode": "numeric", "additionalAcceptedAnswers": ["0,5", "0.50", "половина", "1/2"] }"""));

        Assert.That(question.OpenTextRule, Is.EqualTo(new OpenTextRule(OpenTextMode.Numeric)));
    }

    [Test]
    public async Task Generate_Extras_AreCappedAtLimit()
    {
        var extras = Enumerable.Range(1, QuizLimits.MaxAdditionalAcceptedAnswers + 4).Select(n => $"term{n}");
        var question = await GenerateSingle(OpenTextQuizJson(
            "term0",
            $$"""{ "additionalAcceptedAnswers": {{JsonSerializer.Serialize(extras)}} }"""));

        Assert.That(question.OpenTextRule!.AdditionalAcceptedAnswers, Has.Count.EqualTo(QuizLimits.MaxAdditionalAcceptedAnswers));
    }

    [Test]
    public async Task Generate_OmittedOrDefaultRule_StaysPlainText()
    {
        var omitted = await GenerateSingle(OpenTextQuizJson("Paris", rule: null));
        var explicitDefault = await GenerateSingle(OpenTextQuizJson("Paris", """{ "mode": "text" }"""));

        Assert.That(omitted.OpenTextRule, Is.Null);
        Assert.That(explicitDefault.OpenTextRule, Is.Null);
    }

    [Test]
    public void Generate_UnknownMode_Throws()
    {
        var client = new FakeLlmChatClient(OpenTextQuizJson("4", """{ "mode": "regex" }"""), OkAuditJson(1));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            new QuizGenerationService(client).Generate(Request("Math", 1, QuizGenerationQuestionTypes.OpenText), Settings));

        Assert.That(ex!.Message, Is.EqualTo("У вопроса 1 неподдерживаемый режим открытого ответа «regex»."));
    }

    [TestCase("single-choice")]
    [TestCase("order")]
    [TestCase("matching")]
    public void ToQuestion_RuleOnNonOpenText_Throws(string type)
    {
        var choices = type switch
        {
            "single-choice" => """[{ "text": "a", "isCorrect": true }, { "text": "b" }, { "text": "c" }]""",
            "matching" => """[{ "text": "a", "match": "1" }, { "text": "b", "match": "2" }, { "text": "c", "match": "3" }]""",
            _ => """[{ "text": "a" }, { "text": "b" }, { "text": "c" }]"""
        };
        var document = GeneratedQuizParser.DeserializeDocument($$"""
            {
              "title": "T",
              "questions": [
                { "prompt": "Q", "type": "{{type}}", "openTextRule": { "mode": "numeric" }, "choices": {{choices}} }
              ]
            }
            """);

        var ex = Assert.Throws<QuizGenerationException>(() =>
            GeneratedQuizParser.ToQuestion(document.Questions![0], 0, assignPoints: false));

        Assert.That(ex!.Message, Is.EqualTo("Вопрос 1 не открытый и не должен содержать openTextRule."));
    }

    [Test]
    public async Task BuildSystemPrompt_DocumentsOpenTextModes()
    {
        var client = new FakeLlmChatClient(OpenTextQuizJson("4", """{ "mode": "numeric" }"""), OkAuditJson(1));

        await new QuizGenerationService(client).Generate(Request("Math", 1, QuizGenerationQuestionTypes.OpenText), Settings);

        var prompt = client.SystemPrompts[0];
        Assert.That(prompt, Does.Contain("Optional \"openTextRule\" sets \"mode\": \"text\" (default — omit rule), \"numeric\", or \"program-output\""));
        Assert.That(prompt, Does.Match("\"openTextRule\": \\{ \"mode\": \"numeric\" \\},\\s*\"acceptedAnswer\": \"4\""));
        Assert.That(prompt, Does.Contain("\"openTextRule\": { \"mode\": \"program-output\" }"));
        Assert.That(prompt, Does.Contain("\"numericTolerance\""));
        Assert.That(prompt, Does.Contain("\"ignoreWhitespace\": true"));
        Assert.That(prompt, Does.Contain("checker already accepts case, spacing, ё/е, and decimal-separator variants"));
        Assert.That(prompt, Does.Contain("Only open-text questions may include openTextRule."));
    }

    private static async Task<QuestionContent> GenerateSingle(string json)
    {
        var client = new FakeLlmChatClient(json, OkAuditJson(1));
        var generated = await new QuizGenerationService(client)
            .Generate(Request("Topic", 1, QuizGenerationQuestionTypes.OpenText), Settings);
        Assert.That(client.CallCount, Is.EqualTo(2));
        return generated.Questions.Single();
    }

    private static string OpenTextQuizJson(string acceptedAnswer, string? rule)
    {
        var ruleJson = rule is null ? string.Empty : $"\"openTextRule\": {rule},";
        return $$"""
            {
              "title": "Open",
              "questions": [
                {
                  "prompt": "What is the answer?",
                  "type": "open-text",
                  {{ruleJson}}
                  "acceptedAnswer": {{JsonSerializer.Serialize(acceptedAnswer)}}
                }
              ]
            }
            """;
    }
}
