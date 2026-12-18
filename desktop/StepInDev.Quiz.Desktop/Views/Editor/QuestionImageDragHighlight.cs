using Avalonia.Input;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Tracks which question card shows the image-file drag-over highlight.
/// </summary>
internal sealed class QuestionImageDragHighlight
{
    private QuestionEditorViewModel? _imageDragOverQuestion;

    public void Set(QuestionEditorViewModel question)
    {
        if (ReferenceEquals(_imageDragOverQuestion, question))
        {
            return;
        }

        if (_imageDragOverQuestion is not null)
        {
            _imageDragOverQuestion.IsImageDragOver = false;
        }

        question.IsImageDragOver = true;
        _imageDragOverQuestion = question;
    }

    public void Clear(QuestionEditorViewModel question)
    {
        question.IsImageDragOver = false;
        if (ReferenceEquals(_imageDragOverQuestion, question))
        {
            _imageDragOverQuestion = null;
        }
    }

    public void Reset()
    {
        if (_imageDragOverQuestion is null)
        {
            return;
        }

        _imageDragOverQuestion.IsImageDragOver = false;
        _imageDragOverQuestion = null;
    }

    public static bool HasImageFile(DragEventArgs e) => TryGetImagePath(e) is not null;

    public static string? TryGetImagePath(DragEventArgs e)
    {
        if (e.DataTransfer is null || !e.DataTransfer.Contains(DataFormat.File))
        {
            return null;
        }

        return PromptPaste.TryGetImagePath(e.DataTransfer.TryGetFiles());
    }
}
