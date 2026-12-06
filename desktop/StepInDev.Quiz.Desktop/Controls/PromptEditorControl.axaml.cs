using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.Controls;

/// <summary>
/// Question prompt editor: Markdown text box with a formatting toolbar, a visual table editor,
/// and a preview that renders the prompt the way students see it.
/// </summary>
public partial class PromptEditorControl : UserControl
{
    private static readonly PromptClipboardPaste SharedPromptPaste = new();
    private QuestionEditorViewModel? _question;
    private PromptPreviewControl? _promptPreview;
    private bool _promptFocusedOnce;
    private bool _isTableDialogOpen;

    public PromptEditorControl()
    {
        InitializeComponent();
        PromptBox.KeyDown += QuestionFieldKeyboard.HandleKeyDown;
        PromptBox.GotFocus += (_, _) => _promptFocusedOnce = true;
        PromptBox.PastingFromClipboard += OnPromptPastingFromClipboard;
        DataContextChanged += OnDataContextChanged;
    }

    internal bool IsPreviewing => PreviewToggleButton.IsChecked == true;

    internal bool HasPromptPreview => _promptPreview is not null;

    internal PromptPreviewControl PromptPreview => EnsurePreview();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Subscribe(DataContext as QuestionEditorViewModel);
        if (IsPreviewing)
        {
            EnsurePreview().Update(PromptBox.Text);
        }
    }

    /// <summary>
    /// Most cards are never previewed, so the preview control is built on first use.
    /// </summary>
    private PromptPreviewControl EnsurePreview()
    {
        if (_promptPreview is null)
        {
            _promptPreview = new PromptPreviewControl { IsVisible = false };
            EditorHost.Children.Add(_promptPreview);
        }

        return _promptPreview;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Subscribe(null);
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (this.IsAttachedToVisualTree())
        {
            Subscribe(DataContext as QuestionEditorViewModel);
        }

        _promptFocusedOnce = false;
        PreviewToggleButton.IsChecked = false;
    }

    private void Subscribe(QuestionEditorViewModel? question)
    {
        if (ReferenceEquals(question, _question))
        {
            return;
        }

        if (_question is not null)
        {
            _question.PropertyChanged -= OnQuestionPropertyChanged;
        }

        _question = question;
        if (_question is not null)
        {
            _question.PropertyChanged += OnQuestionPropertyChanged;
        }
    }

    private void OnQuestionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (IsPreviewing && e.PropertyName == nameof(QuestionEditorViewModel.Prompt))
        {
            EnsurePreview().Update(_question?.Prompt);
        }
    }

    private void OnPreviewToggleChanged(object? sender, RoutedEventArgs e)
    {
        var preview = IsPreviewing;
        if (preview)
        {
            var promptPreview = EnsurePreview();
            promptPreview.Update(PromptBox.Text);
            promptPreview.IsVisible = true;
        }
        else if (_promptPreview is not null)
        {
            _promptPreview.IsVisible = false;
        }

        PromptBox.IsVisible = !preview;
        InlineCodeButton.IsEnabled = !preview;
        CodeBlockButton.IsEnabled = !preview;
        TableButton.IsEnabled = !preview;
        if (!preview && PreviewToggleButton.IsFocused)
        {
            PromptBox.Focus();
        }
    }

    private static async void OnPromptPastingFromClipboard(object? sender, RoutedEventArgs e) =>
        await SharedPromptPaste.HandleAsync(sender, e);

    private void OnInlineCodeClick(object? sender, RoutedEventArgs e)
    {
        MoveCaretToEndIfNeverFocused();
        TextBoxFormatting.ToggleInlineCode(PromptBox);
    }

    /// <summary>
    /// A prompt that was never clicked into has its caret at 0; toolbar inserts belong after the
    /// question text, not before it.
    /// </summary>
    private void MoveCaretToEndIfNeverFocused()
    {
        if (_promptFocusedOnce)
        {
            return;
        }

        var length = PromptBox.Text?.Length ?? 0;
        PromptBox.SelectionStart = length;
        PromptBox.SelectionEnd = length;
        PromptBox.CaretIndex = length;
    }

    private void OnCodeBlockButtonClick(object? sender, RoutedEventArgs e) =>
        PromptCodeBlockMenu.ShowAt(CodeBlockButton);

    internal void InsertCodeBlockFromMenu(string? language)
    {
        TextBoxFormatting.LastCodeLanguage = string.IsNullOrEmpty(language) ? null : language;
        MoveCaretToEndIfNeverFocused();
        // The menu flyout returns focus to the button as it closes; edit after that settles.
        var question = DataContext;
        Dispatcher.UIThread.Post(() =>
        {
            if (this.IsAttachedToVisualTree() && !IsPreviewing && ReferenceEquals(DataContext, question))
            {
                TextBoxFormatting.InsertCodeBlock(PromptBox, language);
            }
        });
    }

    private async void OnTableButtonClick(object? sender, RoutedEventArgs e)
    {
        if (_isTableDialogOpen || TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        MoveCaretToEndIfNeverFocused();
        var question = DataContext;
        var text = PromptBox.Text ?? string.Empty;
        // Same anchor as the insert in ApplyEditedTable, so a new table never lands inside an existing one.
        var caret = Math.Clamp(Math.Max(PromptBox.SelectionStart, PromptBox.SelectionEnd), 0, text.Length);
        var located = PromptTableCodec.TryFindTableAtCaret(text, caret);
        var dialog = new TableEditorWindow(
            located?.Table ?? PromptTableCodec.CreateDefault(),
            isEditingExisting: located is not null);

        _isTableDialogOpen = true;
        EditableMarkdownTable? edited;
        try
        {
            edited = await dialog.ShowDialog<EditableMarkdownTable?>(owner);
        }
        finally
        {
            _isTableDialogOpen = false;
        }

        if (!this.IsAttachedToVisualTree() || IsPreviewing || !ReferenceEquals(DataContext, question))
        {
            return;
        }

        if (edited is null)
        {
            PromptBox.Focus();
            return;
        }

        ApplyEditedTable(edited, located);
    }

    private void ApplyEditedTable(EditableMarkdownTable table, LocatedMarkdownTable? located)
    {
        var markdown = PromptTableCodec.Serialize(table);
        TextBoxFormatting.Apply(PromptBox, (text, start, end) =>
        {
            if (located is not null)
            {
                return PromptFormatting.ReplaceRangeWithBlock(text, located.StartOffset, located.EndOffset, markdown);
            }

            var after = Math.Max(start, end);
            var insertAt = InsertionPointOutsideCodeFence(text ?? string.Empty, after, after);
            return PromptFormatting.InsertBlock(text, insertAt.Start, markdown);
        });
    }

    /// <summary>
    /// A table typed inside a code fence would render as code, so it goes after the closing fence
    /// (or at the end of the prompt when the fence is unclosed).
    /// </summary>
    private static (int Start, int End) InsertionPointOutsideCodeFence(string text, int start, int end)
    {
        var caret = Math.Clamp(Math.Min(start, end), 0, text.Length);
        if (!PromptPaste.IsInsideCodeFence(text, caret))
        {
            return (start, end);
        }

        var lines = PromptMarkdownSyntax.SplitLines(text);
        var caretLine = lines.Count - 1;
        for (var index = 0; index < lines.Count; index++)
        {
            if (caret <= lines[index].End)
            {
                caretLine = index;
                break;
            }
        }

        var openingIsCaretLine = PromptMarkdownSyntax.IsFenceLine(lines[caretLine].Text)
            && lines.Take(caretLine).Count(line => PromptMarkdownSyntax.IsFenceLine(line.Text)) % 2 == 0;
        for (var index = openingIsCaretLine ? caretLine + 1 : caretLine; index < lines.Count; index++)
        {
            if (PromptMarkdownSyntax.IsFenceLine(lines[index].Text))
            {
                return (lines[index].End, lines[index].End);
            }
        }

        return (text.Length, text.Length);
    }
}
