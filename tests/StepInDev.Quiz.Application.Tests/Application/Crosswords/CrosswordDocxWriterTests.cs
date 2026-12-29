using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class CrosswordDocxWriterTests
{
    [Test]
    public void Write_IncludesBlankGridCluesPageBreakAndAnswerGrid()
    {
        var entries = new[]
        {
            new CrosswordEntry("КОТ", "домашнее животное"),
            new CrosswordEntry("ТОК", "движение зарядов")
        };
        var generated = CrosswordGenerator.Generate(entries, new Random(1));
        Assert.That(generated.Layout.PlacedCount, Is.EqualTo(2));

        var bytes = CrosswordDocxWriter.Write(generated, "Тестовый кроссворд");

        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var body = word.MainDocumentPart!.Document!.Body!;
        var text = body.InnerText;

        Assert.That(text, Does.Contain("Тестовый кроссворд"));
        Assert.That(text, Does.Contain("По горизонтали"));
        Assert.That(text, Does.Contain("По вертикали"));
        Assert.That(text, Does.Contain("Ответы"));
        Assert.That(text, Does.Contain("домашнее животное"));
        Assert.That(text, Does.Contain("движение зарядов"));

        var tables = body.Elements<Table>().ToList();
        Assert.That(tables, Has.Count.EqualTo(2));

        var blankLetters = ExtractLetterRuns(tables[0]);
        var answerLetters = ExtractLetterRuns(tables[1]);
        Assert.That(blankLetters, Is.Empty);
        Assert.That(answerLetters, Does.Contain("К"));
        Assert.That(answerLetters, Does.Contain("О"));
        Assert.That(answerLetters, Does.Contain("Т"));

        Assert.That(body.Descendants<Break>().Any(b => b.Type?.Value == BreakValues.Page), Is.True);

        var clueParagraphs = body.Elements<Paragraph>()
            .Where(paragraph =>
                paragraph.InnerText.Contains("домашнее животное", StringComparison.Ordinal)
                || paragraph.InnerText.Contains("движение зарядов", StringComparison.Ordinal))
            .ToList();
        Assert.That(clueParagraphs, Has.Count.EqualTo(2));
        foreach (var clue in clueParagraphs)
        {
            Assert.That(clue.ParagraphProperties?.SpacingBetweenLines?.Before?.Value, Is.EqualTo("0"));
            Assert.That(clue.ParagraphProperties?.SpacingBetweenLines?.After?.Value, Is.EqualTo("0"));
        }
    }

    [Test]
    public void Write_OmitsUnplacedWordsFromAnswerPage()
    {
        var entries = new[]
        {
            new CrosswordEntry("КОТ", "животное"),
            new CrosswordEntry("ТОК", "ток"),
            new CrosswordEntry("МИР", "вселенная")
        };
        var generated = CrosswordGenerator.Generate(entries, new Random(7));
        Assert.That(generated.Unplaced, Does.Contain("МИР"));

        var bytes = CrosswordDocxWriter.Write(generated, "Кроссворд");
        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var text = word.MainDocumentPart!.Document!.Body!.InnerText;

        Assert.That(text, Does.Not.Contain("Не удалось разместить"));
        Assert.That(text, Does.Not.Contain("МИР"));
    }

    [Test]
    public void Write_ProducesValidOpenXmlPackage()
    {
        var generated = CrosswordGenerator.Generate(
            [new CrosswordEntry("КОТ", "животное")],
            new Random(1));
        var bytes = CrosswordDocxWriter.Write(generated, "Один");

        using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        Assert.That(archive.GetEntry("word/document.xml"), Is.Not.Null);
        var documentXml = archive.GetEntry("word/document.xml")!;
        using var entryStream = documentXml.Open();
        var xml = XDocument.Load(entryStream);
        Assert.That(xml.Root, Is.Not.Null);
        Assert.That(Encoding.UTF8.GetString(bytes.AsSpan(0, 2).ToArray()), Is.EqualTo("PK"));
    }

    [Test]
    public void Write_PlacesClueNumbersTopLeftWithoutSuperscript()
    {
        var generated = CrosswordGenerator.Generate(
            [
                new CrosswordEntry("КОТ", "животное"),
                new CrosswordEntry("ТОК", "ток")
            ],
            new Random(1));
        var bytes = CrosswordDocxWriter.Write(generated, "Кроссворд");

        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var blankGrid = word.MainDocumentPart!.Document!.Body!.Elements<Table>().First();
        var numberedCell = blankGrid.Descendants<TableCell>()
            .First(cell =>
            {
                var text = cell.InnerText.Trim();
                return text.Length > 0 && text.All(char.IsDigit);
            });

        Assert.That(
            numberedCell.TableCellProperties?.TableCellVerticalAlignment?.Val?.Value,
            Is.EqualTo(TableVerticalAlignmentValues.Top));

        var numberParagraph = numberedCell.Elements<Paragraph>().First();
        Assert.That(
            numberParagraph.ParagraphProperties?.Justification?.Val?.Value,
            Is.EqualTo(JustificationValues.Left));

        var numberRun = numberParagraph.Elements<Run>().First();
        Assert.That(numberRun.RunProperties?.VerticalTextAlignment, Is.Null);
        Assert.That(numberRun.RunProperties?.FontSize?.Val?.Value, Is.EqualTo("20"));
        Assert.That(numberRun.InnerText, Does.Match(@"^\d+$"));
    }

    [Test]
    public void Write_PrefillsHyphenInBlankAndAnswerGrids()
    {
        var generated = CrosswordGenerator.Generate(
            [new CrosswordEntry("ЧАТ-БОТ", "виртуальный помощник")],
            new Random(1));
        Assert.That(generated.Layout.PlacedCount, Is.EqualTo(1));

        var bytes = CrosswordDocxWriter.Write(generated, "Чат-бот");
        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var tables = word.MainDocumentPart!.Document!.Body!.Elements<Table>().ToList();
        Assert.That(tables, Has.Count.EqualTo(2));

        var blankHyphens = ExtractHyphenCells(tables[0]);
        var answerHyphens = ExtractHyphenCells(tables[1]);
        Assert.That(blankHyphens, Has.Count.EqualTo(1));
        Assert.That(answerHyphens, Has.Count.EqualTo(1));
        Assert.That(ExtractLetterRuns(tables[0]), Is.Empty);
        Assert.That(ExtractLetterRuns(tables[1]), Does.Contain("Ч"));
        Assert.That(ExtractLetterRuns(tables[1]), Does.Contain("А"));
        Assert.That(ExtractLetterRuns(tables[1]), Does.Contain("Т"));
        Assert.That(ExtractLetterRuns(tables[1]), Does.Contain("Б"));
        Assert.That(ExtractLetterRuns(tables[1]), Does.Contain("О"));
    }

    [Test]
    public void Write_PrefillsApostropheAndOmitsSpellcheckLanguageOnGridLetters()
    {
        var generated = CrosswordGenerator.Generate(
            [new CrosswordEntry("КАМП'ЮТАР", "прылада")],
            new Random(1));
        var bytes = CrosswordDocxWriter.Write(generated, "Камп'ютар");
        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var tables = word.MainDocumentPart!.Document!.Body!.Elements<Table>().ToList();
        Assert.That(tables, Has.Count.EqualTo(2));

        Assert.That(ExtractSeparatorCells(tables[0], "'"), Has.Count.EqualTo(1));
        Assert.That(ExtractSeparatorCells(tables[1], "'"), Has.Count.EqualTo(1));
        Assert.That(ExtractLetterRuns(tables[0]), Is.Empty);

        var answerLetterRuns = tables[1].Elements<TableRow>()
            .SelectMany(row => row.Elements<TableCell>())
            .SelectMany(cell => cell.Elements<Paragraph>().Skip(1))
            .SelectMany(p => p.Elements<Run>())
            .ToList();
        Assert.That(answerLetterRuns, Has.Count.EqualTo(9));
        Assert.That(answerLetterRuns.All(run => run.RunProperties?.Languages is null), Is.True);
        Assert.That(answerLetterRuns.All(run => run.RunProperties?.NoProof is not null), Is.True);
    }

    [Test]
    public void Write_ScalesTwentyColumnGridToFitPortraitWidth()
    {
        var wide = CrosswordLayout.FromPlacements(
            rows: 1,
            columns: 20,
            [
                new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "АЛГОРИТМ", "План действий"),
                new CrosswordPlacement(2, 0, 9, CrosswordDirection.Across, "ИНФОРМАТИКА", "Наука об информации")
            ]);
        Assert.That(wide.Columns, Is.EqualTo(20));

        var wideBytes = CrosswordDocxWriter.Write(wide, "Широкий кроссворд");
        using (var stream = new MemoryStream(wideBytes))
        using (var word = WordprocessingDocument.Open(stream, false))
        {
            foreach (var table in word.MainDocumentPart!.Document!.Body!.Elements<Table>())
            {
                AssertGridCellSize(table, cellSizeTwips: 450);
                var width = int.Parse(
                    table.GetFirstChild<TableProperties>()!.TableWidth!.Width!.Value!,
                    System.Globalization.CultureInfo.InvariantCulture);
                Assert.That(width, Is.LessThanOrEqualTo(9000));
            }
        }

        var generated = CrosswordGenerator.Generate(
            [new CrosswordEntry("КОТ", "животное")],
            new Random(1));
        var smallBytes = CrosswordDocxWriter.Write(generated, "Кот");
        using var smallStream = new MemoryStream(smallBytes);
        using var smallWord = WordprocessingDocument.Open(smallStream, false);
        foreach (var table in smallWord.MainDocumentPart!.Document!.Body!.Elements<Table>())
        {
            AssertGridCellSize(table, cellSizeTwips: 482);
        }
    }

    private static void AssertGridCellSize(Table table, int cellSizeTwips)
    {
        var cellSizeText = cellSizeTwips.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.That(
            table.GetFirstChild<TableGrid>()!.Elements<GridColumn>().Select(column => column.Width?.Value),
            Has.All.EqualTo(cellSizeText));
        Assert.That(
            table.Elements<TableRow>()
                .Select(row => row.GetFirstChild<TableRowProperties>()?.GetFirstChild<TableRowHeight>()?.Val?.Value),
            Has.All.EqualTo((uint)cellSizeTwips));
        Assert.That(
            table.Descendants<TableCell>()
                .Select(cell => cell.TableCellProperties?.TableCellWidth?.Width?.Value),
            Has.All.EqualTo(cellSizeText));
    }

    [Test]
    public void Write_ReservesNumberLineInEveryAnswerLetterCell()
    {
        var generated = CrosswordGenerator.Generate(
            [
                new CrosswordEntry("КОТ", "животное"),
                new CrosswordEntry("ТОК", "ток")
            ],
            new Random(1));
        var bytes = CrosswordDocxWriter.Write(generated, "Кроссворд");

        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var answerGrid = word.MainDocumentPart!.Document!.Body!.Elements<Table>().Last();

        var letterCells = answerGrid.Elements<TableRow>()
            .SelectMany(row => row.Elements<TableCell>())
            .Where(cell => ExtractLetterRuns(cell).Count == 1)
            .ToList();
        Assert.That(letterCells, Has.Count.GreaterThan(1));

        var numbered = 0;
        var unnumbered = 0;
        foreach (var cell in letterCells)
        {
            var paragraphs = cell.Elements<Paragraph>().ToList();
            Assert.That(paragraphs, Has.Count.EqualTo(2));

            var numberParagraph = paragraphs[0];
            Assert.That(
                numberParagraph.ParagraphProperties?.Justification?.Val?.Value,
                Is.EqualTo(JustificationValues.Left));
            AssertExactLineSpacing(numberParagraph);

            var numberRun = numberParagraph.Elements<Run>().First();
            Assert.That(numberRun.RunProperties?.FontSize?.Val?.Value, Is.EqualTo("20"));
            var numberText = numberParagraph.InnerText;
            if (string.IsNullOrWhiteSpace(numberText))
            {
                Assert.That(numberText, Is.EqualTo(" "));
                unnumbered++;
            }
            else
            {
                Assert.That(numberText, Does.Match(@"^\d+$"));
                numbered++;
            }

            var letterParagraph = paragraphs[1];
            Assert.That(
                letterParagraph.ParagraphProperties?.Justification?.Val?.Value,
                Is.EqualTo(JustificationValues.Center));
            AssertExactLineSpacing(letterParagraph);
            var letter = letterParagraph.InnerText.Trim();
            Assert.That(letter, Has.Length.EqualTo(1));
            Assert.That(char.IsLetter(letter[0]), Is.True);
        }

        Assert.That(numbered, Is.GreaterThan(0));
        Assert.That(unnumbered, Is.GreaterThan(0));
    }

    private static void AssertExactLineSpacing(Paragraph paragraph)
    {
        Assert.That(paragraph.ParagraphProperties?.SpacingBetweenLines?.Line?.Value, Is.EqualTo("200"));
        Assert.That(
            paragraph.ParagraphProperties?.SpacingBetweenLines?.LineRule?.Value,
            Is.EqualTo(LineSpacingRuleValues.Exact));
    }

    private static List<string> ExtractLetterRuns(OpenXmlElement element)
    {
        var letters = new List<string>();
        foreach (var text in element.Descendants<Text>())
        {
            var value = text.Text?.Trim() ?? string.Empty;
            if (value.Length == 1 && char.IsLetter(value[0]))
            {
                letters.Add(value);
            }
        }

        return letters;
    }

    private static List<TableCell> ExtractHyphenCells(Table table) =>
        ExtractSeparatorCells(table, "-");

    private static List<TableCell> ExtractSeparatorCells(Table table, string separator) =>
        table.Elements<TableRow>()
            .SelectMany(row => row.Elements<TableCell>())
            .Where(cell => cell.Elements<Paragraph>().Skip(1).FirstOrDefault()?.InnerText.Trim() == separator)
            .ToList();
}
