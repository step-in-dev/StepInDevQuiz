using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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
    private readonly PromptClipboardPaste _promptPaste = new();
    private QuestionEditorViewModel? _question;
    private (int Start, int End)? _editingTableRange;
    private bool _promptFocusedOnce;

    public PromptEditorControl()
    {
        InitializeComponent();
        TableEditor.Submitted += OnTableSubmitted;
        TableEditor.Cancelled += OnTableCancelled;
        PromptBox.KeyDown += QuestionFieldKeyboard.HandleKeyDown;
        PromptBox.GotFocus += (_, _) => _promptFocusedOnce = true;
        DataContextChanged += OnDataContextChanged;
    }

    internal bool IsPreviewing => PreviewToggleButton.IsChecked == true;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Subscribe(DataContext as QuestionEditorViewModel);
        if (IsPreviewing)
        {
            PromptPreview.Update(PromptBox.Text);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Subscribe(null);
        HideTableFlyout();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (this.IsAttachedToVisualTree())
        {
            Subscribe(DataContext as QuestionEditorViewModel);
        }

        _promptFocusedOnce = false;
        HideTableFlyout();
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
            PromptPreview.Update(_question?.Prompt);
        }
    }

    private void OnPreviewToggleChanged(object? sender, RoutedEventArgs e)
    {
        var preview = IsPreviewing;
        if (preview)
        {
            HideTableFlyout();
            PromptPreview.Update(PromptBox.Text);
        }

        PromptBox.IsVisible = !preview;
        PromptPreview.IsVisible = preview;
        InlineCodeButton.IsEnabled = !preview;
        CodeBlockButton.IsEnabled = !preview;
        TableButton.IsEnabled = !preview;
        if (!preview && PreviewToggleButton.IsFocused)
        {
            PromptBox.Focus();
        }
    }

    private async void OnPromptPastingFromClipboard(object? sender, RoutedEventArgs e) =>
        await _promptPaste.HandleAsync(sender, e);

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

    private void OnCodeBlockLanguageClick(object? sender, RoutedEventArgs e)
    {
        var language = (sender as MenuItem)?.Tag as string;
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

    private void OnTableButtonClick(object? sender, RoutedEventArgs e)
    {
        MoveCaretToEndIfNeverFocused();
        var text = PromptBox.Text ?? string.Empty;
        // Same anchor as the insert in OnTableSubmitted, so a new table never lands inside an existing one.
        var caret = Math.Clamp(Math.Max(PromptBox.SelectionStart, PromptBox.SelectionEnd), 0, text.Length);
        var located = PromptTableCodec.TryFindTableAtCaret(text, caret);
        _editingTableRange = located is null ? null : (located.StartOffset, located.EndOffset);
        TableEditor.Load(located?.Table ?? PromptTableCodec.CreateDefault(), isEditingExisting: located is not null);
        FlyoutBase.ShowAttachedFlyout(TableButton);
        Dispatcher.UIThread.Post(TableEditor.FocusFirstCell, DispatcherPriority.Loaded);
    }

    private void OnTableSubmitted(object? sender, EditableMarkdownTable table)
    {
        var markdown = PromptTableCodec.Serialize(table);
        var range = _editingTableRange;
        HideTableFlyout();
        TextBoxFormatting.Apply(PromptBox, (text, start, end) =>
        {
            if (range is { } existing)
            {
                return PromptFormatting.ReplaceRangeWithBlock(text, existing.Start, existing.End, markdown);
            }

            var after = Math.Max(start, end);
            var insertAt = InsertionPointOutsideCodeFence(text ?? string.Empty, after, after);
            return PromptFormatting.InsertBlock(text, insertAt.Start, markdown);
        });
    }

    private void OnTableCancelled(object? sender, EventArgs e)
    {
        HideTableFlyout();
        PromptBox.Focus();
    }

    private void HideTableFlyout()
    {
        _editingTableRange = null;
        FlyoutBase.GetAttachedFlyout(TableButton)?.Hide();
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
