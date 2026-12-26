using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class TypingTextEditorView : UserControl
{
    private TypingTextEditorViewModel? _attachedViewModel;

    public TypingTextEditorView()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        AttachViewModel(DataContext as TypingTextEditorViewModel);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        AttachViewModel(DataContext as TypingTextEditorViewModel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        AttachViewModel(null);
    }

    private void AttachViewModel(TypingTextEditorViewModel? viewModel)
    {
        if (ReferenceEquals(_attachedViewModel, viewModel))
        {
            return;
        }

        if (_attachedViewModel is not null)
        {
            _attachedViewModel.PropertyChanged -= OnEditorPropertyChanged;
            _attachedViewModel.GetBodyCaretIndex = null;
            _attachedViewModel.SelectBodyRange = null;
        }

        _attachedViewModel = viewModel;
        if (viewModel is null)
        {
            return;
        }

        viewModel.PropertyChanged += OnEditorPropertyChanged;
        viewModel.GetBodyCaretIndex = () => Math.Max(BodyTextBox.SelectionStart, BodyTextBox.SelectionEnd);
        viewModel.SelectBodyRange = (index, length) =>
        {
            BodyTextBox.Focus();
            BodyTextBox.CaretIndex = index;
            BodyTextBox.SelectionStart = index;
            BodyTextBox.SelectionEnd = index + length;
        };
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TypingTextEditorViewModel.ModeText)
            or nameof(TypingTextEditorViewModel.HintsText)
            or nameof(TypingTextEditorViewModel.IsControlMode)
            or nameof(TypingTextEditorViewModel.IsPracticeMode))
        {
            TypingSettingsStrip.InvalidateMeasure();
        }
    }
}
