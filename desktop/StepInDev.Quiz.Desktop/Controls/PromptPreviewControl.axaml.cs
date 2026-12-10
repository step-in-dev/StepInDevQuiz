using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.Controls;

/// <summary>
/// Read-only rendering of a question prompt that matches the student player's typography.
/// </summary>
public partial class PromptPreviewControl : UserControl
{
    internal const string EmptyPromptText = "Текст вопроса пока пуст";

    private static readonly IBrush TextBrush = Brush.Parse("#1D2A3A");
    private static readonly IBrush CodeBackground = Brush.Parse("#F6F9F8");
    private static readonly IBrush CodeForeground = Brush.Parse("#0A3D38");
    private static readonly IBrush CodeBorder = Brush.Parse("#B8C0CC");
    private static readonly IBrush InlineCodeBackground = Brush.Parse("#E6F0EE");
    private static readonly IBrush KeywordBrush = Brush.Parse("#0B5394");
    private static readonly IBrush StringBrush = Brush.Parse("#8F3F1B");
    private static readonly IBrush CommentBrush = Brush.Parse("#5C6F6C");
    private static readonly IBrush LineNumberBrush = Brush.Parse("#4F6663");
    private static readonly IBrush LineNumberBorder = Brush.Parse("#D7E3E0");

    public static readonly StyledProperty<string?> PromptProperty =
        AvaloniaProperty.Register<PromptPreviewControl, string?>(nameof(Prompt));

    private bool _hasRendered;

    public PromptPreviewControl()
    {
        InitializeComponent();
    }

    public string? Prompt
    {
        get => GetValue(PromptProperty);
        set => SetValue(PromptProperty, value);
    }

    internal Panel Blocks => BlocksPanel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (!_hasRendered)
        {
            Render(Prompt);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PromptProperty)
        {
            Render(change.GetNewValue<string?>());
        }
    }

    public void Update(string? prompt)
    {
        if (!string.Equals(Prompt, prompt, StringComparison.Ordinal))
        {
            SetCurrentValue(PromptProperty, prompt);
            return;
        }

        Render(prompt);
    }

    private void Render(string? prompt)
    {
        _hasRendered = true;
        BlocksPanel.Children.Clear();
        var blocks = PromptPreviewParser.Parse(prompt);
        if (blocks.Count == 0)
        {
            BlocksPanel.Children.Add(new TextBlock
            {
                Text = EmptyPromptText,
                FontStyle = FontStyle.Italic,
                Opacity = 0.6,
                FontSize = 14,
            });
            return;
        }

        foreach (var block in blocks)
        {
            BlocksPanel.Children.Add(block switch
            {
                PromptCodeBlock code => CreateCodeBlock(code),
                PromptTableBlock table => CreateTable(table),
                PromptParagraphBlock paragraph => CreateParagraph(paragraph.Runs),
                _ => new Panel(),
            });
        }
    }

    private static TextBlock CreateParagraph(IReadOnlyList<PromptInlineRun> runs)
    {
        var text = new TextBlock
        {
            Classes = { "prompt-preview-paragraph" },
            TextWrapping = TextWrapping.Wrap,
            FontSize = 14,
            LineHeight = 21,
            Foreground = TextBrush,
        };
        AppendInline(text.Inlines!, runs);
        return text;
    }

    private static void AppendInline(InlineCollection inlines, IReadOnlyList<PromptInlineRun> runs)
    {
        foreach (var run in runs)
        {
            if (!run.IsCode)
            {
                inlines.Add(new Run(run.Text));
                continue;
            }

            inlines.Add(new Run($"\u2009{run.Text}\u2009")
            {
                FontFamily = CodeFonts.Monospace,
                FontWeight = FontWeight.Normal,
                Background = InlineCodeBackground,
                Foreground = TextBrush,
                FontSize = 13,
            });
        }
    }

    private static Border CreateCodeBlock(PromptCodeBlock block)
    {
        var language = PromptCodeHighlighter.ResolveLanguage(block.Language);
        var lines = PromptCodeHighlighter.TokenizeByLine(block.Code, language);
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            RowDefinitions = new RowDefinitions(string.Join(',', Enumerable.Repeat("Auto", lines.Count))),
        };
        var showLineNumbers = lines.Count >= 2;
        for (var index = 0; index < lines.Count; index++)
        {
            if (showLineNumbers)
            {
                var number = CodeText(new[] { new PromptCodeToken(PromptCodeTokenKind.Text, (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)) });
                number.Foreground = LineNumberBrush;
                number.TextAlignment = TextAlignment.Right;
                var gutter = new Border
                {
                    Child = number,
                    Padding = new Thickness(10, 0, 8, 0),
                    BorderBrush = LineNumberBorder,
                    BorderThickness = new Thickness(0, 0, 1, 0),
                };
                Grid.SetRow(gutter, index);
                grid.Children.Add(gutter);
            }

            var line = CodeText(lines[index]);
            line.Margin = new Thickness(showLineNumbers ? 10 : 12, 0, 12, 0);
            Grid.SetRow(line, index);
            Grid.SetColumn(line, 1);
            grid.Children.Add(line);
        }

        var content = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = grid,
            Padding = new Thickness(0, 8),
        };

        return new Border
        {
            Classes = { "prompt-preview-code" },
            Background = CodeBackground,
            BorderBrush = CodeBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Child = content,
        };
    }

    private static TextBlock CodeText(IEnumerable<PromptCodeToken> tokens)
    {
        var text = new TextBlock
        {
            FontFamily = CodeFonts.Monospace,
            FontSize = 13,
            LineHeight = 20,
            Foreground = CodeForeground,
        };
        foreach (var token in tokens)
        {
            var run = new Run(token.Text);
            switch (token.Kind)
            {
                case PromptCodeTokenKind.Keyword:
                    run.Foreground = KeywordBrush;
                    run.FontWeight = FontWeight.Bold;
                    break;
                case PromptCodeTokenKind.String:
                    run.Foreground = StringBrush;
                    break;
                case PromptCodeTokenKind.Comment:
                    run.Foreground = CommentBrush;
                    run.FontStyle = FontStyle.Italic;
                    break;
            }

            text.Inlines!.Add(run);
        }

        return text;
    }

    private static ScrollViewer CreateTable(PromptTableBlock table)
    {
        var columns = table.Headers.Count;
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions(string.Join(',', Enumerable.Repeat("Auto", columns))),
            RowDefinitions = new RowDefinitions(string.Join(',', Enumerable.Repeat("Auto", table.Rows.Count + 1))),
        };
        for (var column = 0; column < columns; column++)
        {
            var isCorner = table.HasRowHeaders && column == 0;
            grid.Children.Add(TableCell(table.Headers[column], table.Alignments[column], 0, column, header: !isCorner, shaded: true));
        }

        for (var row = 0; row < table.Rows.Count; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var isRowHeader = table.HasRowHeaders && column == 0;
                grid.Children.Add(TableCell(table.Rows[row][column], table.Alignments[column], row + 1, column, isRowHeader, isRowHeader));
            }
        }

        return new ScrollViewer
        {
            Classes = { "prompt-preview-table" },
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            HorizontalAlignment = HorizontalAlignment.Left,
            Content = new Border
            {
                BorderBrush = CodeBorder,
                BorderThickness = new Thickness(1, 1, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = grid,
            },
        };
    }

    private static Border TableCell(
        IReadOnlyList<PromptInlineRun> runs,
        QuizDocxTableAlignment alignment,
        int row,
        int column,
        bool header,
        bool shaded)
    {
        var text = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 320,
            FontSize = 14,
            Foreground = TextBrush,
            FontWeight = header ? FontWeight.SemiBold : FontWeight.Normal,
            TextAlignment = alignment switch
            {
                QuizDocxTableAlignment.Center => TextAlignment.Center,
                QuizDocxTableAlignment.Right => TextAlignment.Right,
                _ => TextAlignment.Left,
            },
        };
        AppendInline(text.Inlines!, runs);
        var cell = new Border
        {
            Child = text,
            Padding = new Thickness(8, 5),
            BorderBrush = CodeBorder,
            BorderThickness = new Thickness(0, 0, 1, 1),
            Background = shaded ? CodeBackground : Brushes.White,
        };
        Grid.SetRow(cell, row);
        Grid.SetColumn(cell, column);
        return cell;
    }
}
