using Avalonia.Controls;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Applies <see cref="PromptFormatting"/> edits to prompt and answer text boxes as one undo step.
/// </summary>
internal static class TextBoxFormatting
{
    /// <summary>
    /// Language last picked from «Блок кода» this session; Ctrl+Shift+E reuses it
    /// (plain fence until a language is chosen).
    /// </summary>
    public static string? LastCodeLanguage { get; set; }

    public static void ToggleInlineCode(TextBox box) =>
        Apply(box, PromptFormatting.ToggleInlineCode);

    public static void InsertCodeBlock(TextBox box, string? language) =>
        Apply(box, (text, start, end) => PromptFormatting.InsertCodeBlock(text, start, end, language));

    public static void Apply(TextBox box, Func<string?, int, int, TextEditResult> transform)
    {
        ArgumentNullException.ThrowIfNull(box);
        ArgumentNullException.ThrowIfNull(transform);

        EditorOf(box.DataContext)?.FlushPendingHistoryCheckpoint();
        var result = transform(box.Text, box.SelectionStart, box.SelectionEnd);
        if (!string.Equals(result.Text, box.Text ?? string.Empty, StringComparison.Ordinal))
        {
            box.Text = result.Text;
            if (box.DataContext is QuestionEditorViewModel question
                && box.Name == "PromptBox"
                && question.Prompt != result.Text)
            {
                question.Prompt = result.Text;
            }
        }

        // Setting CaretIndex collapses a selection, so it goes first.
        box.CaretIndex = result.SelectionEnd;
        box.SelectionStart = result.SelectionStart;
        box.SelectionEnd = result.SelectionEnd;
        box.Focus();
    }

    private static QuizEditorViewModel? EditorOf(object? dataContext) =>
        dataContext switch
        {
            QuestionEditorViewModel question => question.Editor,
            ChoiceEditorViewModel choice => choice.Question.Editor,
            _ => null,
        };
}
