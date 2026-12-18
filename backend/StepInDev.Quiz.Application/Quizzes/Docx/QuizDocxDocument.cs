namespace StepInDev.Quiz.Application.Quizzes;

public sealed record QuizDocxDocument(
    string Title,
    IReadOnlyList<QuizDocxQuestionBlock> Questions,
    IReadOnlyList<QuizDocxAnswer> Answers);

public sealed record QuizDocxQuestionBlock(
    int Number,
    IReadOnlyList<QuizDocxLine> PromptLines,
    QuizDocxBodyKind BodyKind,
    IReadOnlyList<QuizDocxLine> OptionLines,
    IReadOnlyList<QuizDocxLine> MatchingTerms,
    IReadOnlyList<QuizDocxLine> MatchingMeanings,
    int Points = 1,
    QuizDocxImage? Image = null);

public sealed record QuizDocxImage(
    byte[] Data,
    string ContentType,
    int Width,
    int Height);

public sealed record QuizDocxAnswer(int Number, IReadOnlyList<QuizDocxSegment> Segments);

public sealed record QuizDocxLine(
    IReadOnlyList<QuizDocxSegment> Segments,
    QuizDocxTable? Table = null,
    bool PlainInlineCode = false);

public sealed record QuizDocxTable(
    IReadOnlyList<QuizDocxTableAlignment> Alignments,
    IReadOnlyList<QuizDocxTableCell> Headers,
    IReadOnlyList<IReadOnlyList<QuizDocxTableCell>> Rows);

public sealed record QuizDocxTableCell(IReadOnlyList<QuizDocxSegment> Segments);

public enum QuizDocxTableAlignment
{
    Left = 0,
    Center = 1,
    Right = 2
}

public sealed record QuizDocxSegment(QuizDocxSegmentKind Kind, string Text);

public enum QuizDocxSegmentKind
{
    Text = 0,
    InlineCode = 1,
    CodeLine = 2,
    CodeLineNumber = 3,
    CodeIndent = 4
}

public enum QuizDocxBodyKind
{
    Options = 0,
    OpenBlank = 1,
    MatchingColumns = 2
}

internal static class QuizDocxLetters
{
    // Russian exam-style letters: skip Ё and Й.
    private const string Alphabet = "АБВГДЕЖЗИКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ";

    public static string Label(int index)
    {
        if (index < 0 || index >= Alphabet.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Too many options for letter labels.");
        }

        return Alphabet[index] + ".";
    }

    public static char Letter(int index)
    {
        if (index < 0 || index >= Alphabet.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Too many options for letter labels.");
        }

        return Alphabet[index];
    }
}
