using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed class QuestionAnalyticsRowViewModel
{
    public const int HighSuccessPercent = 70;
    public const int MediumSuccessPercent = 40;

    public QuestionAnalyticsRowViewModel(QuestionAnalytics question, Action<Guid> discuss)
    {
        ArgumentNullException.ThrowIfNull(question);
        ArgumentNullException.ThrowIfNull(discuss);

        QuestionId = question.QuestionId;
        NumberText = string.Create(CultureInfo.CurrentCulture, $"{question.Number}.");
        PromptPreview = FormatPromptPreview(question.Prompt);
        IsDeleted = question.IsDeleted;
        CorrectPercent = question.CorrectPercent;
        var seen = question.SeenCount > 0;
        CorrectPercentText = seen
            ? string.Create(CultureInfo.CurrentCulture, $"{question.CorrectPercent}% верно")
            : "Нет ответов";
        CountsText = string.Create(
            CultureInfo.CurrentCulture,
            $"Верно {question.CorrectCount} · Неверно {question.WrongCount} · Без ответа {question.SkippedCount}");
        CorrectBar = new GridLength(Math.Max(question.CorrectPercent, 0), GridUnitType.Star);
        RemainderBar = new GridLength(Math.Max(100 - question.CorrectPercent, 0.01), GridUnitType.Star);
        IsHighSuccess = seen && question.CorrectPercent >= HighSuccessPercent;
        IsMediumSuccess = seen && question.CorrectPercent is >= MediumSuccessPercent and < HighSuccessPercent;
        IsLowSuccess = seen && question.CorrectPercent < MediumSuccessPercent;
        BreakdownText = FormatBreakdown(question);
        HasBreakdown = BreakdownText.Length > 0;
        DiscussCommand = new RelayCommand(() => discuss(question.QuestionId));
    }

    public Guid QuestionId { get; }

    public string NumberText { get; }

    public string PromptPreview { get; }

    public bool IsDeleted { get; }

    public int CorrectPercent { get; }

    public string CorrectPercentText { get; }

    public string CountsText { get; }

    public GridLength CorrectBar { get; }

    public GridLength RemainderBar { get; }

    public bool IsHighSuccess { get; }

    public bool IsMediumSuccess { get; }

    public bool IsLowSuccess { get; }

    public string BreakdownText { get; }

    public bool HasBreakdown { get; }

    public IRelayCommand DiscussCommand { get; }

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex RepeatedWhitespace = new(
        @"\s+",
        RegexOptions.CultureInvariant | RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex FencedCode = new(
        @"```[^\n]*\n?(.*?)```",
        RegexOptions.CultureInvariant | RegexOptions.Compiled | RegexOptions.Singleline,
        RegexTimeout);

    private static string FormatPromptPreview(string prompt)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return string.Empty;
        }

        var withoutFences = FencedCode.Replace(prompt, match =>
        {
            var body = match.Groups[1].Value.ReplaceLineEndings(" ").Trim();
            return body.Length == 0 ? " " : $" {body} ";
        });

        var lines = withoutFences.ReplaceLineEndings("\n").Split('\n');
        var parts = new List<string>(lines.Length);
        foreach (var rawLine in lines)
        {
            var line = FlattenMarkdownTableLine(rawLine.Trim());
            if (line.Length == 0)
            {
                continue;
            }

            line = UnwrapInlineMarkdown(StripHeadingPrefix(line));
            if (line.Length > 0)
            {
                parts.Add(line);
            }
        }

        var collapsed = RepeatedWhitespace.Replace(string.Join(" ", parts), " ").Trim();
        return TruncatePlain(collapsed);
    }

    private static string FlattenMarkdownTableLine(string line)
    {
        if (line.IndexOf('|') < 0)
        {
            return line;
        }

        var inner = line.Trim('|').Trim();
        if (inner.Length > 0 && inner.All(static c => c is '-' or ':' or ' ' or '|'))
        {
            return string.Empty;
        }

        if (line[0] != '|')
        {
            return line;
        }

        return string.Join(
            " ",
            inner.Split('|', StringSplitOptions.TrimEntries).Where(static cell => cell.Length > 0));
    }

    private static string StripHeadingPrefix(string line) =>
        Regex.Replace(line, @"^#{1,6}\s+", string.Empty, RegexOptions.CultureInvariant, RegexTimeout);

    private static string UnwrapInlineMarkdown(string text)
    {
        text = Replace(text, "`([^`]+)`", "$1");
        text = Replace(text, @"\*\*(.+?)\*\*", "$1");
        text = Replace(text, @"__(.+?)__", "$1");
        text = Replace(text, @"(?<!\*)\*(?!\*)(.+?)(?<!\*)\*(?!\*)", "$1");
        text = Replace(text, @"(?<!_)_(?!_)(.+?)(?<!_)_(?!_)", "$1");
        return text.Replace("```", string.Empty, StringComparison.Ordinal);
    }

    private static string Replace(string text, string pattern, string replacement) =>
        Regex.Replace(text, pattern, replacement, RegexOptions.CultureInvariant, RegexTimeout);

    private static string TruncatePlain(string text)
    {
        if (text.Length <= 160)
        {
            return text;
        }

        return string.Concat(text.AsSpan(0, 157), "…");
    }

    private static string FormatBreakdown(QuestionAnalytics question)
    {
        return question.Type switch
        {
            QuizTakingService.SingleChoiceType or QuizTakingService.MultipleChoiceType
                => FormatChoiceBreakdown(question),
            QuizTakingService.OpenTextType => FormatOpenTextBreakdown(question.OpenText),
            QuizTakingService.MatchingType => FormatMatchingBreakdown(question.Matching),
            QuizTakingService.OrderType => FormatOrderBreakdown(question.Order),
            _ => string.Empty
        };
    }

    private static string FormatChoiceBreakdown(QuestionAnalytics question)
    {
        if (question.Choices is not { Count: > 0 })
        {
            return string.Empty;
        }

        var lines = question.Choices
            .Where(choice => !choice.IsCorrect && choice.Count > 0)
            .OrderByDescending(choice => choice.Count)
            .Take(3)
            .Select(choice =>
                string.Create(
                    CultureInfo.CurrentCulture,
                    $"«{choice.Text}» — {choice.Count} ({choice.Percent}%)"))
            .ToList();
        return string.Join(Environment.NewLine, lines);
    }

    private static string FormatOpenTextBreakdown(OpenTextAnalytics? openText)
    {
        if (openText is null)
        {
            return string.Empty;
        }

        var lines = openText.WrongAnswers
            .Select(item => string.Create(CultureInfo.CurrentCulture, $"«{item.Text}» — {item.Count}"))
            .ToList();
        if (openText.OtherWrongCount > 0)
        {
            lines.Add(string.Create(
                CultureInfo.CurrentCulture,
                $"{QuizAnalyticsService.OtherWrongAnswersLabel} — {openText.OtherWrongCount}"));
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static string FormatMatchingBreakdown(MatchingAnalytics? matching)
    {
        if (matching is null)
        {
            return string.Empty;
        }

        var lines = new List<string>();
        foreach (var term in matching.Terms)
        {
            if (term.WrongMatches.Count == 0)
            {
                continue;
            }

            var top = term.WrongMatches[0];

            lines.Add(string.Create(
                CultureInfo.CurrentCulture,
                $"«{term.Term}»: «{top.Text}» — {top.Count}"));
            if (lines.Count == 3)
            {
                break;
            }
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static string FormatOrderBreakdown(OrderAnalytics? order)
    {
        if (order is null || order.WrongSequences.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(
            Environment.NewLine,
            order.WrongSequences.Take(3).Select(item =>
                string.Create(
                    CultureInfo.CurrentCulture,
                    $"{string.Join(" → ", item.Sequence)} — {item.Count}")));
    }
}
