using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizDocxDocumentBuilder
{
    private static readonly QuizDocxSegment LineBreak = new(QuizDocxSegmentKind.Text, "\n");

    private readonly Random _random;

    public QuizDocxDocumentBuilder(Random? random = null)
    {
        _random = random ?? Random.Shared;
    }

    public QuizDocxDocument Build(
        QuizAggregate quiz,
        IReadOnlyDictionary<string, QuizImageData>? images = null)
    {
        ArgumentNullException.ThrowIfNull(quiz);

        var questions = quiz.Questions.OrderBy(question => question.Order).ToList();
        var blocks = new List<QuizDocxQuestionBlock>(questions.Count);
        var answers = new List<QuizDocxAnswer>(questions.Count);

        for (var index = 0; index < questions.Count; index++)
        {
            var number = index + 1;
            var (block, answer) = BuildQuestion(number, questions[index], images);
            blocks.Add(block);
            answers.Add(answer);
        }

        var title = string.IsNullOrWhiteSpace(quiz.Title) ? "Тест" : quiz.Title.Trim();
        return new QuizDocxDocument(title, blocks, answers);
    }

    private (QuizDocxQuestionBlock Block, QuizDocxAnswer Answer) BuildQuestion(
        int number,
        Question question,
        IReadOnlyDictionary<string, QuizImageData>? images)
    {
        var (block, answer) = question.Type switch
        {
            QuestionType.SingleChoice => BuildChoiceQuestion(number, question, multi: false),
            QuestionType.MultipleChoice => BuildChoiceQuestion(number, question, multi: true),
            QuestionType.OpenText => BuildOpenText(number, question),
            QuestionType.Order => BuildOrder(number, question),
            QuestionType.Matching => BuildMatching(number, question),
            _ => throw new InvalidOperationException($"Unsupported question type «{question.Type}».")
        };

        return (block with { Image = ResolveImage(question.ImageId, images) }, answer);
    }

    private static QuizDocxImage? ResolveImage(
        string? imageId,
        IReadOnlyDictionary<string, QuizImageData>? images)
    {
        if (string.IsNullOrWhiteSpace(imageId) || images is null)
        {
            return null;
        }

        if (!images.TryGetValue(imageId, out var data))
        {
            throw new InvalidQuizException($"Изображение вопроса не найдено («{imageId}»).");
        }

        return new QuizDocxImage(data.Data, data.ContentType, data.Width, data.Height);
    }

    private (QuizDocxQuestionBlock Block, QuizDocxAnswer Answer) BuildChoiceQuestion(
        int number,
        Question question,
        bool multi)
    {
        var ordered = question.Choices.OrderBy(choice => choice.Order).ToList();
        var display = ordered.Select(choice => choice.Id).ToList();
        ShuffleDistinct(display);

        var byId = ordered.ToDictionary(choice => choice.Id);
        var lines = new List<QuizDocxLine>();
        var correctLetters = new List<string>();

        for (var index = 0; index < display.Count; index++)
        {
            var choice = byId[display[index]];
            var prefix = QuizDocxLetters.Label(index);
            lines.AddRange(MarkStandaloneCode(prefix, QuizDocxPlainText.PrefixedLines(
                prefix,
                choice.Text)));
            if (choice.IsCorrect)
            {
                correctLetters.Add(QuizDocxLetters.Letter(index).ToString());
            }
        }

        string answerText;
        if (multi)
        {
            answerText = string.Join(", ", correctLetters);
        }
        else if (correctLetters.Count > 0)
        {
            answerText = correctLetters[0];
        }
        else
        {
            answerText = string.Empty;
        }

        return (
            new QuizDocxQuestionBlock(
                number,
                PromptLines(question.Prompt),
                QuizDocxBodyKind.Options,
                lines,
                [],
                [],
                question.Points),
            new QuizDocxAnswer(number, QuizDocxPlainText.PlainAnswer(answerText)));
    }

    private static (QuizDocxQuestionBlock Block, QuizDocxAnswer Answer) BuildOpenText(int number, Question question)
    {
        return (
            new QuizDocxQuestionBlock(
                number,
                PromptLines(question.Prompt),
                QuizDocxBodyKind.OpenBlank,
                [],
                [],
                [],
                question.Points),
            new QuizDocxAnswer(
                number,
                question.OpenTextRule is { Mode: OpenTextMode.ProgramOutput } rule
                    ? ProgramOutputAnswerSegments(question.AcceptedAnswer, rule)
                    : QuizDocxPlainText.AnswerSegments(
                        OpenTextKeyFormatter.Format(question.AcceptedAnswer, question.OpenTextRule))));
    }

    // Program output is literal text: no Markdown parsing, monospace, line breaks kept.
    private static List<QuizDocxSegment> ProgramOutputAnswerSegments(string? primary, OpenTextRule rule)
    {
        var answers = new List<string> { NormalizeLineEndings(primary ?? string.Empty) };
        answers.AddRange((rule.AdditionalAcceptedAnswers ?? [])
            .Where(extra => !string.IsNullOrWhiteSpace(extra))
            .Select(NormalizeLineEndings));
        var segments = new List<QuizDocxSegment>();
        if (answers.All(answer => !answer.Contains('\n', StringComparison.Ordinal)))
        {
            AppendSingleLineProgramOutputAlternatives(segments, answers);
            return segments;
        }

        for (var index = 0; index < answers.Count; index++)
        {
            if (index > 0)
            {
                segments.Add(LineBreak);
                segments.Add(new QuizDocxSegment(QuizDocxSegmentKind.Text, "также:"));
                segments.Add(LineBreak);
            }

            var lines = answers[index].Split('\n');
            for (var line = 0; line < lines.Length; line++)
            {
                if (line > 0)
                {
                    segments.Add(LineBreak);
                }

                segments.Add(new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, lines[line]));
            }
        }

        return segments;
    }

    private static void AppendSingleLineProgramOutputAlternatives(List<QuizDocxSegment> segments, List<string> answers)
    {
        segments.Add(new QuizDocxSegment(QuizDocxSegmentKind.InlineCode, answers[0]));
        if (answers.Count <= 1)
        {
            return;
        }

        segments.Add(new QuizDocxSegment(QuizDocxSegmentKind.Text, " (также: "));
        for (var index = 1; index < answers.Count; index++)
        {
            if (index > 1)
            {
                segments.Add(new QuizDocxSegment(QuizDocxSegmentKind.Text, ", "));
            }

            segments.Add(new QuizDocxSegment(QuizDocxSegmentKind.InlineCode, answers[index]));
        }

        segments.Add(new QuizDocxSegment(QuizDocxSegmentKind.Text, ")"));
    }

    private static string NormalizeLineEndings(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').TrimEnd('\n');

    private (QuizDocxQuestionBlock Block, QuizDocxAnswer Answer) BuildOrder(int number, Question question)
    {
        var ordered = question.Choices.OrderBy(choice => choice.Order).ToList();
        var display = ordered.Select(choice => choice.Id).ToList();
        ShuffleDistinct(display);

        var byId = ordered.ToDictionary(choice => choice.Id);
        var lines = new List<QuizDocxLine>();
        var letterById = new Dictionary<Guid, char>(display.Count);
        for (var index = 0; index < display.Count; index++)
        {
            var id = display[index];
            letterById[id] = QuizDocxLetters.Letter(index);
            var prefix = QuizDocxLetters.Label(index);
            lines.AddRange(MarkStandaloneCode(prefix, BuildOrderStepLines(
                prefix,
                byId[id].Text)));
        }

        var answer = string.Join(", ", ordered.Select(choice => letterById[choice.Id].ToString()));
        return (
            new QuizDocxQuestionBlock(
                number,
                PromptLines(question.Prompt),
                QuizDocxBodyKind.Options,
                lines,
                [],
                [],
                question.Points),
            new QuizDocxAnswer(number, QuizDocxPlainText.PlainAnswer(answer)));
    }

    private static IReadOnlyList<QuizDocxLine> BuildOrderStepLines(string label, string stepText)
    {
        var (indentSpaces, body) = OrderStepIndentation.Split(stepText);
        var stepLines = QuizDocxPlainText.PrefixedLines(label, body);
        if (indentSpaces <= 0 || stepLines.Count == 0 || stepLines[0].Table is not null)
        {
            return stepLines;
        }

        var firstSegments = stepLines[0].Segments;
        if (firstSegments.Count < 2 || firstSegments[0].Kind != QuizDocxSegmentKind.Text)
        {
            return stepLines;
        }

        var spaces = new string(
            ' ',
            Math.Min(indentSpaces, OrderStepIndentation.MaxRenderIndentSpaces));
        var updated = new List<QuizDocxSegment>(firstSegments.Count + 1)
        {
            firstSegments[0],
            new(QuizDocxSegmentKind.CodeIndent, spaces)
        };
        for (var i = 1; i < firstSegments.Count; i++)
        {
            updated.Add(firstSegments[i]);
        }

        var result = stepLines.ToList();
        result[0] = new QuizDocxLine(updated);
        return result;
    }

    private (QuizDocxQuestionBlock Block, QuizDocxAnswer Answer) BuildMatching(int number, Question question)
    {
        var pairs = question.Choices.OrderBy(choice => choice.Order).ToList();
        var terms = new List<QuizDocxLine>(pairs.Count);
        for (var index = 0; index < pairs.Count; index++)
        {
            var prefix = $"{index + 1}.";
            terms.Add(MarkStandaloneCode(prefix, QuizDocxPlainText.PrefixedLine(
                prefix,
                pairs[index].Text)));
        }

        var meaningIds = pairs.Select(choice => choice.Id).ToList();
        ShuffleDistinct(meaningIds);

        var byId = pairs.ToDictionary(choice => choice.Id);
        var meanings = new List<QuizDocxLine>(meaningIds.Count);
        var letterById = new Dictionary<Guid, char>(meaningIds.Count);
        for (var index = 0; index < meaningIds.Count; index++)
        {
            var id = meaningIds[index];
            letterById[id] = QuizDocxLetters.Letter(index);
            var prefix = QuizDocxLetters.Label(index);
            meanings.Add(MarkStandaloneCode(prefix, QuizDocxPlainText.PrefixedLine(
                prefix,
                byId[id].Match)));
        }

        var answerParts = pairs.Select((pair, index) => $"{index + 1} — {letterById[pair.Id]}");
        var answer = string.Join(", ", answerParts);

        return (
            new QuizDocxQuestionBlock(
                number,
                PromptLines(question.Prompt),
                QuizDocxBodyKind.MatchingColumns,
                [],
                terms,
                meanings,
                question.Points),
            new QuizDocxAnswer(number, QuizDocxPlainText.PlainAnswer(answer)));
    }

    private static IReadOnlyList<QuizDocxLine> PromptLines(string prompt) =>
        QuizDocxPlainText.Parse(prompt, lineNumbers: true, tables: true);

    private static IReadOnlyList<QuizDocxLine> MarkStandaloneCode(
        string prefix,
        IReadOnlyList<QuizDocxLine> lines) =>
        lines.Count == 1 && IsStandalonePrefixedInlineCode(prefix, lines[0].Segments)
            ? [lines[0] with { PlainInlineCode = true }]
            : lines;

    private static QuizDocxLine MarkStandaloneCode(string prefix, QuizDocxLine line) =>
        IsStandalonePrefixedInlineCode(prefix, line.Segments)
            ? line with { PlainInlineCode = true }
            : line;

    private static bool IsStandalonePrefixedInlineCode(
        string prefix,
        IReadOnlyList<QuizDocxSegment> segments)
    {
        if (segments.Count < 2
            || segments[0].Kind != QuizDocxSegmentKind.Text
            || segments[0].Text != $"{prefix} ")
        {
            return false;
        }

        var inlineCodeCount = 0;
        for (var index = 1; index < segments.Count; index++)
        {
            var segment = segments[index];
            if (segment.Kind == QuizDocxSegmentKind.InlineCode)
            {
                inlineCodeCount++;
            }
            else if (!IsIgnorableAroundStandaloneCode(segment))
            {
                return false;
            }
        }

        return inlineCodeCount == 1;
    }

    private static bool IsIgnorableAroundStandaloneCode(QuizDocxSegment segment) =>
        segment.Kind switch
        {
            QuizDocxSegmentKind.CodeIndent => true,
            QuizDocxSegmentKind.Text => !segment.Text.Contains('\n', StringComparison.Ordinal)
                && string.IsNullOrWhiteSpace(segment.Text),
            _ => false
        };

    private void ShuffleDistinct(List<Guid> ids)
    {
        if (ids.Count < 2)
        {
            return;
        }

        var original = ids.ToList();
        for (var index = ids.Count - 1; index > 0; index--)
        {
            var swapIndex = _random.Next(index + 1);
            (ids[index], ids[swapIndex]) = (ids[swapIndex], ids[index]);
        }

        if (ids.SequenceEqual(original))
        {
            (ids[0], ids[1]) = (ids[1], ids[0]);
        }
    }
}
