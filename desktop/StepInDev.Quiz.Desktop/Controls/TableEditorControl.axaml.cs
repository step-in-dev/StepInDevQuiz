using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.Controls;

/// <summary>
/// Visual editor for a Markdown pipe table: cells, column alignment, and the
/// «empty top-left cell = row headers» convention used by the student player.
/// Cells navigate like a spreadsheet and accept a range pasted from Excel.
/// </summary>
public partial class TableEditorControl : UserControl
{
    private const string DismissIcon = "DismissIcon";

    private readonly List<QuizDocxTableAlignment> _alignments = [];
    private readonly List<string> _headers = [];
    private readonly List<List<string>> _rows = [];
    private readonly List<TextBox> _headerBoxes = [];
    private readonly List<List<TextBox>> _rowBoxes = [];
    private readonly TableCellClipboardPaste _cellPaste = new();
    private EditableMarkdownTable? _initialTable;
    private bool _loading;

    public TableEditorControl()
    {
        InitializeComponent();
        Load(PromptTableCodec.CreateDefault(), isEditingExisting: false);
    }

    internal event EventHandler<EditableMarkdownTable>? Submitted;

    internal event EventHandler? Cancelled;

    internal bool IsEditingExisting { get; private set; }

    internal int ColumnCount => _headers.Count;

    internal int BodyRowCount => _rows.Count;

    internal IReadOnlyList<TextBox> HeaderBoxes => _headerBoxes;

    internal IReadOnlyList<IReadOnlyList<TextBox>> RowBoxes => _rowBoxes;

    internal bool HasUnsavedChanges => !PromptTableCodec.AreEqual(_initialTable, BuildTable());

    internal void Load(EditableMarkdownTable table, bool isEditingExisting)
    {
        ArgumentNullException.ThrowIfNull(table);

        IsEditingExisting = isEditingExisting;
        SubmitButton.Content = isEditingExisting ? "Применить" : "Вставить";
        ShowHint(truncated: false);

        var columns = table.Headers.Count;
        _alignments.Clear();
        _alignments.AddRange(Enumerable.Range(0, columns).Select(column =>
            column < table.Alignments.Count ? table.Alignments[column] : QuizDocxTableAlignment.Left));
        _headers.Clear();
        _headers.AddRange(table.Headers);
        _rows.Clear();
        _rows.AddRange(table.Rows.Select(row =>
            Enumerable.Range(0, columns).Select(column => column < row.Count ? row[column] : string.Empty).ToList()));

        _loading = true;
        RowHeadersCheckBox.IsChecked = table.HasRowHeaders;
        _loading = false;
        Rebuild();
        _initialTable = BuildTable();
    }

    /// <summary>A new table selects its first header so typing replaces «Столбец 1».</summary>
    internal void FocusFirstCell()
    {
        var selectAll = !IsEditingExisting;
        if (!TryFocusCell(new TableCellPosition(0, 0), selectAll)
            && !TryFocusCell(new TableCellPosition(0, 1), selectAll))
        {
            TryFocusCell(new TableCellPosition(1, 0), selectAll);
        }
    }

    internal EditableMarkdownTable BuildTable()
    {
        Capture();
        var rowHeaders = RowHeadersCheckBox.IsChecked == true;
        var headers = _headers.Select((header, column) => column switch
        {
            0 when rowHeaders => string.Empty,
            0 when string.IsNullOrWhiteSpace(header) => PromptTableCodec.DefaultHeader(0),
            _ => header,
        }).ToList();
        return new EditableMarkdownTable(
            _alignments.ToList(),
            headers,
            _rows.Select(static row => (IReadOnlyList<string>)row.ToList()).ToList());
    }

    internal void AddColumn()
    {
        Capture();
        if (_headers.Count >= PromptTableCodec.MaxColumns)
        {
            return;
        }

        _alignments.Add(QuizDocxTableAlignment.Left);
        _headers.Add(PromptTableCodec.DefaultHeader(_headers.Count));
        foreach (var row in _rows)
        {
            row.Add(string.Empty);
        }

        Rebuild();
        TryFocusCell(new TableCellPosition(0, _headers.Count - 1), selectAll: true);
    }

    internal void AddRow(int focusColumn = 0)
    {
        Capture();
        if (_rows.Count >= PromptTableCodec.MaxBodyRows)
        {
            return;
        }

        _rows.Add(Enumerable.Repeat(string.Empty, _headers.Count).ToList());
        Rebuild();
        TryFocusCell(new TableCellPosition(_rows.Count, Math.Clamp(focusColumn, 0, _headers.Count - 1)), selectAll: false);
    }

    internal void RemoveColumn(int column)
    {
        Capture();
        if (_headers.Count <= PromptTableCodec.MinColumns)
        {
            return;
        }

        _alignments.RemoveAt(column);
        _headers.RemoveAt(column);
        foreach (var row in _rows)
        {
            row.RemoveAt(column);
        }

        if (column == 0 && RowHeadersCheckBox.IsChecked == true)
        {
            // The row-header column is gone; the next column keeps its own header.
            _loading = true;
            RowHeadersCheckBox.IsChecked = false;
            _loading = false;
        }

        Rebuild();
        FocusNear(0, column);
    }

    private void RemoveRow(int row)
    {
        Capture();
        if (_rows.Count <= PromptTableCodec.MinBodyRows)
        {
            return;
        }

        _rows.RemoveAt(row);
        Rebuild();
        FocusNear(row + 1, 0);
    }

    private void CycleAlignment(int column)
    {
        Capture();
        _alignments[column] = _alignments[column] switch
        {
            QuizDocxTableAlignment.Left => QuizDocxTableAlignment.Center,
            QuizDocxTableAlignment.Center => QuizDocxTableAlignment.Right,
            _ => QuizDocxTableAlignment.Left,
        };
        Rebuild();
        FocusNear(0, column);
    }

    /// <summary>The clicked tool button went away with the rebuilt grid; keep keyboard focus on a cell.</summary>
    private void FocusNear(int row, int column)
    {
        var target = new TableCellPosition(Math.Clamp(row, 0, _rows.Count), Math.Clamp(column, 0, _headers.Count - 1));
        if (!TryFocusCell(target, selectAll: false))
        {
            TryFocusCell(target with { Row = 1 }, selectAll: false);
        }
    }

    private void Capture()
    {
        for (var column = 0; column < _headerBoxes.Count && column < _headers.Count; column++)
        {
            // The disabled row-header corner shows blank; keep the header it hides for when row headers go off.
            if (_headerBoxes[column].IsEnabled)
            {
                _headers[column] = _headerBoxes[column].Text ?? string.Empty;
            }
        }

        for (var row = 0; row < _rowBoxes.Count && row < _rows.Count; row++)
        {
            for (var column = 0; column < _rowBoxes[row].Count && column < _rows[row].Count; column++)
            {
                _rows[row][column] = _rowBoxes[row][column].Text ?? string.Empty;
            }
        }
    }

    private void Rebuild()
    {
        var columns = _headers.Count;
        var rowHeaders = RowHeadersCheckBox.IsChecked == true;
        CellsGrid.Children.Clear();
        CellsGrid.ColumnDefinitions = new ColumnDefinitions(string.Join(',', Enumerable.Repeat("Auto", columns + 1)));
        CellsGrid.RowDefinitions = new RowDefinitions(string.Join(',', Enumerable.Repeat("Auto", _rows.Count + 2)));
        _headerBoxes.Clear();
        _rowBoxes.Clear();

        for (var column = 0; column < columns; column++)
        {
            Place(CreateColumnTools(column, columns), 0, column);
            var corner = rowHeaders && column == 0;
            var header = CreateCell(new TableCellPosition(0, column), corner ? string.Empty : _headers[column]);
            header.PlaceholderText = corner ? string.Empty : PromptTableCodec.DefaultHeader(column);
            header.IsEnabled = !corner;
            header.Classes.Add("header");
            _headerBoxes.Add(header);
            Place(header, 1, column);
        }

        for (var row = 0; row < _rows.Count; row++)
        {
            var boxes = new List<TextBox>(columns);
            for (var column = 0; column < columns; column++)
            {
                var cell = CreateCell(new TableCellPosition(row + 1, column), _rows[row][column]);
                cell.PlaceholderText = "Значение";
                cell.Classes.Set("rowHeader", rowHeaders && column == 0);
                boxes.Add(cell);
                Place(cell, row + 2, column);
            }

            _rowBoxes.Add(boxes);
            var rowIndex = row;
            var removeRow = ToolButton(DismissIcon, "Удалить строку", _rows.Count > PromptTableCodec.MinBodyRows, () => RemoveRow(rowIndex));
            removeRow.Margin = new Thickness(0, 0, 0, 6);
            Place(removeRow, row + 2, columns);
        }

        AddColumnButton.IsEnabled = columns < PromptTableCodec.MaxColumns;
        AddRowButton.IsEnabled = _rows.Count < PromptTableCodec.MaxBodyRows;
    }

    private TextBox CreateCell(TableCellPosition position, string text)
    {
        var box = new TextBox { Text = text };
        box.KeyDown += (_, e) => OnCellKeyDown(position, e);
        box.PastingFromClipboard += (_, e) => OnCellPastingFromClipboard(position, box, e);
        return box;
    }

    private StackPanel CreateColumnTools(int column, int columns)
    {
        var (icon, label) = _alignments[column] switch
        {
            QuizDocxTableAlignment.Center => ("TextAlignCenterIcon", "по центру"),
            QuizDocxTableAlignment.Right => ("TextAlignRightIcon", "по правому краю"),
            _ => ("TextAlignLeftIcon", "по левому краю"),
        };
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Margin = new Thickness(0, 0, 6, 4) };
        tools.Children.Add(ToolButton(icon, $"Выравнивание: {label}", enabled: true, () => CycleAlignment(column)));
        tools.Children.Add(ToolButton(DismissIcon, "Удалить столбец", columns > PromptTableCodec.MinColumns, () => RemoveColumn(column)));
        return tools;
    }

    private static Button ToolButton(string iconKey, string tooltip, bool enabled, Action onClick)
    {
        var icon = new PathIcon { Width = 12, Height = 12 };
        icon.Bind(PathIcon.DataProperty, icon.GetResourceObservable(iconKey));
        var button = new Button
        {
            Classes = { "icon", "quiet", "table-tool" },
            IsEnabled = enabled,
            // Tab walks the cells, not the per-column and per-row icon buttons.
            IsTabStop = false,
            VerticalAlignment = VerticalAlignment.Center,
            Content = icon,
        };
        ToolTip.SetTip(button, tooltip);
        button.Click += (_, _) => onClick();
        return button;
    }

    private void Place(Control control, int row, int column)
    {
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
        CellsGrid.Children.Add(control);
    }

    private TextBox? CellAt(TableCellPosition position)
    {
        if (position.Column < 0 || position.Column >= _headerBoxes.Count)
        {
            return null;
        }

        if (position.Row == 0)
        {
            return _headerBoxes[position.Column];
        }

        return position.Row >= 1 && position.Row <= _rowBoxes.Count ? _rowBoxes[position.Row - 1][position.Column] : null;
    }

    private bool TryFocusCell(TableCellPosition position, bool selectAll)
    {
        if (CellAt(position) is not { IsEnabled: true } target)
        {
            return false;
        }

        target.Focus();
        if (selectAll)
        {
            target.SelectAll();
        }

        // A row or column added a moment ago is laid out only after this pass.
        Dispatcher.UIThread.Post(() => target.BringIntoView(), DispatcherPriority.Loaded);
        return true;
    }

    private void OnCellKeyDown(TableCellPosition position, KeyEventArgs e)
    {
        switch (e.Key, e.KeyModifiers)
        {
            case (Key.Enter, KeyModifiers.None):
                e.Handled = true;
                if (position.Row < _rows.Count)
                {
                    TryFocusCell(position with { Row = position.Row + 1 }, selectAll: true);
                }
                else
                {
                    AddRow(position.Column);
                }

                break;
            case (Key.Enter, KeyModifiers.Shift):
                e.Handled = true;
                TryFocusCell(position with { Row = position.Row - 1 }, selectAll: true);
                break;
            case (Key.Tab, KeyModifiers.None):
                e.Handled = FocusNextCell(position);
                break;
            case (Key.Tab, KeyModifiers.Shift):
                e.Handled = FocusPreviousCell(position);
                break;
        }
    }

    /// <summary>Leaves the bottom-right cell of a full-height table to the footer buttons.</summary>
    private bool FocusNextCell(TableCellPosition position)
    {
        if (position.Column + 1 < _headers.Count)
        {
            return TryFocusCell(position with { Column = position.Column + 1 }, selectAll: true);
        }

        if (position.Row < _rows.Count)
        {
            return TryFocusCell(new TableCellPosition(position.Row + 1, 0), selectAll: true);
        }

        if (_rows.Count < PromptTableCodec.MaxBodyRows)
        {
            AddRow();
            return true;
        }

        return false;
    }

    /// <summary>The first header (or the disabled row-header corner) hands focus back to the toolbar.</summary>
    private bool FocusPreviousCell(TableCellPosition position)
    {
        if (position.Column > 0)
        {
            return TryFocusCell(position with { Column = position.Column - 1 }, selectAll: true);
        }

        return position.Row > 0
            && TryFocusCell(new TableCellPosition(position.Row - 1, _headers.Count - 1), selectAll: true);
    }

    private async void OnCellPastingFromClipboard(TableCellPosition position, TextBox box, RoutedEventArgs e) =>
        await _cellPaste.HandleAsync(box, e, pastedRows => PasteGrid(position, pastedRows));

    private void PasteGrid(TableCellPosition position, IReadOnlyList<string[]> pastedRows)
    {
        Capture();
        // The raw first header goes in: the paste never writes the row-header corner, so the header it hides survives.
        var current = new EditableMarkdownTable(
            _alignments.ToList(),
            _headers.ToList(),
            _rows.Select(static row => (IReadOnlyList<string>)row.ToList()).ToList());
        // A range copied with row labels has an empty top-left cell: that is the row-header convention,
        // not a blank first column title.
        if (position == new TableCellPosition(0, 0)
            && pastedRows is [{ Length: > 0 } firstRow, _, ..]
            && string.IsNullOrWhiteSpace(firstRow[0]))
        {
            _loading = true;
            RowHeadersCheckBox.IsChecked = true;
            _loading = false;
        }

        var result = TableGridPaste.Apply(current, position, pastedRows, hasRowHeaders: RowHeadersCheckBox.IsChecked == true);
        ShowHint(result.Truncated);

        _alignments.Clear();
        _alignments.AddRange(result.Table.Alignments);
        _headers.Clear();
        _headers.AddRange(result.Table.Headers);
        _rows.Clear();
        _rows.AddRange(result.Table.Rows.Select(static row => row.ToList()));
        Rebuild();
        TryFocusCell(result.FocusCell, selectAll: false);
    }

    private void ShowHint(bool truncated)
    {
        HintText.Text = truncated
            ? $"Вставлено не всё: в таблице может быть не больше {PromptTableCodec.MaxColumns} столбцов и {PromptTableCodec.MaxBodyRows} строк"
            : "Таблицу из Excel можно вставить прямо в ячейку через Ctrl+V";
        HintText.Classes.Set("truncated", truncated);
    }

    private void OnRowHeadersChanged(object? sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        Capture();
        if (RowHeadersCheckBox.IsChecked != true && _headers.Count > 0 && string.IsNullOrWhiteSpace(_headers[0]))
        {
            _headers[0] = PromptTableCodec.DefaultHeader(0);
        }

        Rebuild();
    }

    private void OnAddColumnClick(object? sender, RoutedEventArgs e) => AddColumn();

    private void OnAddRowClick(object? sender, RoutedEventArgs e) => AddRow();

    private void OnSubmitClick(object? sender, RoutedEventArgs e) => Submitted?.Invoke(this, BuildTable());

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Cancelled?.Invoke(this, EventArgs.Empty);
}
