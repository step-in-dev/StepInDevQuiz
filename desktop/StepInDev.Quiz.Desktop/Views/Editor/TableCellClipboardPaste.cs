using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Paste into a table editor cell: a copied spreadsheet range goes to <c>pasteGrid</c>,
/// anything else is an ordinary text paste into that cell.
/// </summary>
internal sealed class TableCellClipboardPaste
{
    private bool _pastingTextFallback;

    public async Task HandleAsync(TextBox box, RoutedEventArgs e, Action<IReadOnlyList<string[]>> pasteGrid)
    {
        if (_pastingTextFallback || TopLevel.GetTopLevel(box)?.Clipboard is not { } clipboard)
        {
            return;
        }

        e.Handled = true;
        IReadOnlyList<string[]>? pastedRows;
        try
        {
            using var data = await clipboard.TryGetDataAsync();
            pastedRows = TableGridPaste.TryParseTabularText(data is null ? null : await data.TryGetTextAsync());
        }
        catch (Exception)
        {
            pastedRows = null;
        }

        // The grid may have been rebuilt while the clipboard was read.
        if (!box.IsAttachedToVisualTree())
        {
            return;
        }

        if (pastedRows is null)
        {
            PasteTextFallback(box);
            return;
        }

        pasteGrid(pastedRows);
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
