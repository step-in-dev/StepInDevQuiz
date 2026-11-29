using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Paste into a question prompt: prefer clipboard image file/bitmap, else text.
/// </summary>
internal sealed class PromptClipboardPaste
{
    private bool _pastingTextFallback;

    public async Task HandleAsync(object? sender, RoutedEventArgs e)
    {
        if (_pastingTextFallback
            || sender is not TextBox { DataContext: QuestionEditorViewModel question } box
            || TopLevel.GetTopLevel(box)?.Clipboard is not { } clipboard)
        {
            return;
        }

        e.Handled = true;

        IAsyncDataTransfer? data = null;
        Bitmap? bitmap = null;
        var choseImage = false;
        try
        {
            data = await clipboard.TryGetDataAsync();
            if (data is null)
            {
                PasteTextFallback(box);
                return;
            }

            var imagePath = PromptPaste.TryGetImagePath(await data.TryGetFilesAsync());
            var text = await data.TryGetTextAsync();
            var hasBitmap = data.Contains(DataFormat.Bitmap);
            var kind = PromptPaste.Choose(imagePath, text, hasBitmap);

            switch (kind)
            {
                case PromptPasteKind.ImageFile:
                    choseImage = true;
                    await question.SetImageFromFileAsync(imagePath!);
                    return;
                case PromptPasteKind.Bitmap:
                    bitmap = await data.TryGetBitmapAsync();
                    if (bitmap is null)
                    {
                        PasteTextFallback(box);
                        return;
                    }

                    choseImage = true;
                    await question.SetImageFromBitmapAsync(bitmap);
                    return;
                default:
                    TryPasteMarkdownTable(box, text);
                    return;
            }
        }
        catch (Exception)
        {
            // Image attach already decided — do not also insert clipboard text.
            // Clipboard-read failures before that decision still fall back to text paste.
            if (!choseImage)
            {
                PasteTextFallback(box);
            }
        }
        finally
        {
            bitmap?.Dispose();
            data?.Dispose();
        }
    }

    private void TryPasteMarkdownTable(TextBox box, string? text)
    {
        var caret = Math.Min(box.SelectionStart, box.SelectionEnd);
        if (!PromptPaste.IsInsideCodeFence(box.Text, caret)
            && PromptPaste.TryConvertTsvToMarkdownTable(text) is { } markdownTable)
        {
            var insertion = PromptPaste.WrapMarkdownTableForInsertion(
                markdownTable,
                box.Text,
                box.SelectionStart,
                box.SelectionEnd);
            box.SelectedText = insertion;
            if (box.DataContext is QuestionEditorViewModel question
                && question.Prompt != box.Text)
            {
                question.Prompt = box.Text ?? insertion;
            }

            return;
        }

        PasteTextFallback(box);
    }

    private void PasteTextFallback(TextBox box)
    {
        _pastingTextFallback = true;
        try
        {
            box.Paste();
        }
        finally
        {
            _pastingTextFallback = false;
        }
    }
}
