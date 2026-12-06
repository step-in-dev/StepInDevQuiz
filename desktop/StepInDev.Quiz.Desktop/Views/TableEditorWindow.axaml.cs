using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Modal host for the visual table editor. Unlike a flyout it survives outside clicks and
/// switching to another app, and asks before discarding edits.
/// </summary>
public partial class TableEditorWindow : Window
{
    private bool _allowClose;
    private bool _confirmingClose;

    public TableEditorWindow()
        : this(PromptTableCodec.CreateDefault(), isEditingExisting: false)
    {
    }

    internal TableEditorWindow(EditableMarkdownTable table, bool isEditingExisting)
    {
        InitializeComponent();
        ConfirmAsync = (title, message) => ShellDialogs.ConfirmAsync(this, title, message);
        Title = isEditingExisting ? "Редактировать таблицу" : "Новая таблица";
        TableEditor.Load(table, isEditingExisting);
        TableEditor.Submitted += OnSubmitted;
        TableEditor.Cancelled += (_, _) => Close(null);
        Opened += (_, _) => Dispatcher.UIThread.Post(TableEditor.FocusFirstCell, DispatcherPriority.Loaded);
        Closing += OnClosing;
        KeyDown += OnKeyDown;
    }

    internal Func<string, string, Task<bool>> ConfirmAsync { get; set; }

    private void OnSubmitted(object? sender, EditableMarkdownTable table)
    {
        _allowClose = true;
        Close(table);
    }

    /// <summary>On the window, not the editor: keys still arrive when focus is on no control at all.</summary>
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.Control)
        {
            e.Handled = true;
            OnSubmitted(this, TableEditor.BuildTable());
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close(null);
        }
    }

    /// <summary>«Отмена», Esc, and the title-bar close button all end up here.</summary>
    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_allowClose
            || e.CloseReason is not (WindowCloseReason.WindowClosing or WindowCloseReason.Undefined)
            || !TableEditor.HasUnsavedChanges)
        {
            return;
        }

        e.Cancel = true;
        if (!_confirmingClose)
        {
            _ = ConfirmDiscardAndCloseAsync();
        }
    }

    private async Task ConfirmDiscardAndCloseAsync()
    {
        _confirmingClose = true;
        try
        {
            var discard = await ConfirmAsync(
                "Закрыть редактор таблицы?",
                "Внесённые изменения не будут сохранены. Закрыть без сохранения?");
            if (discard)
            {
                _allowClose = true;
                Close(null);
            }
        }
        finally
        {
            _confirmingClose = false;
        }
    }
}
