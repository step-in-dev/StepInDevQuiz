using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.Controls;

/// <summary>
/// Visual editor for a Markdown pipe table: cells, column alignment, and the
/// «empty top-left cell = row headers» convention used by the student player.
/// </summary>
public partial class TableEditorFlyoutControl : UserControl
{
    private const string DismissIcon = "DismissIcon";

    private readonly List<QuizDocxTableAlignment> _alignments = [];
    private readonly List<string> _headers = [];
    private readonly List<List<string>> _rows = [];
    private readonly List<TextBox> _headerBoxes = [];
    private readonly List<List<TextBox>> _rowBoxes = [];
    private bool _loading;

    public TableEditorFlyoutControl()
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

    internal void Load(EditableMarkdownTable table, bool isEditingExisting)
    {
        ArgumentNullException.ThrowIfNull(table);

        IsEditingExisting = isEditingExisting;
        TitleText.Text = isEditingExisting ? "Редактировать таблицу" : "Новая таблица";
        SubmitButton.Content = isEditingExisting ? "Применить" : "Вставить";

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
    }

    internal void FocusFirstCell()
    {
        var first = _headerBoxes.FirstOrDefault(static box => box.IsEnabled)
            ?? _rowBoxes.SelectMany(static row => row).FirstOrDefault();
        first?.Focus();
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
    }

    internal void AddRow()
    {
        Capture();
        if (_rows.Count >= PromptTableCodec.MaxBodyRows)
        {
            return;
        }

        _rows.Add(Enumerable.Repeat(string.Empty, _headers.Count).ToList());
        Rebuild();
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
            var header = new TextBox
            {
                Text = rowHeaders && column == 0 ? string.Empty : _headers[column],
                PlaceholderText = rowHeaders && column == 0 ? string.Empty : PromptTableCodec.DefaultHeader(column),
                IsEnabled = !(rowHeaders && column == 0),
                Classes = { "header" },
            };
            _headerBoxes.Add(header);
            Place(header, 1, column);
        }

        for (var row = 0; row < _rows.Count; row++)
        {
            var boxes = new List<TextBox>(columns);
            for (var column = 0; column < columns; column++)
            {
                var cell = new TextBox { Text = _rows[row][column], PlaceholderText = "Значение" };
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

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.Control)
        {
            e.Handled = true;
            Submitted?.Invoke(this, BuildTable());
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Cancelled?.Invoke(this, EventArgs.Empty);
        }
    }
}
