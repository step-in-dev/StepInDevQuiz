using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace StepInDev.Quiz.Desktop.Views;

public partial class LibraryEmptyStateView : UserControl
{
    public static readonly StyledProperty<Geometry?> IconProperty =
        AvaloniaProperty.Register<LibraryEmptyStateView, Geometry?>(nameof(Icon));

    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<LibraryEmptyStateView, string>(nameof(Title), string.Empty);

    public static readonly StyledProperty<string> DescriptionProperty =
        AvaloniaProperty.Register<LibraryEmptyStateView, string>(nameof(Description), string.Empty);

    public static readonly StyledProperty<string> PrimaryActionTextProperty =
        AvaloniaProperty.Register<LibraryEmptyStateView, string>(nameof(PrimaryActionText), string.Empty);

    public static readonly StyledProperty<ICommand?> PrimaryActionCommandProperty =
        AvaloniaProperty.Register<LibraryEmptyStateView, ICommand?>(nameof(PrimaryActionCommand));

    public static readonly StyledProperty<ICommand?> ImportCommandProperty =
        AvaloniaProperty.Register<LibraryEmptyStateView, ICommand?>(nameof(ImportCommand));

    public static readonly StyledProperty<ICommand?> OpenPacksCommandProperty =
        AvaloniaProperty.Register<LibraryEmptyStateView, ICommand?>(nameof(OpenPacksCommand));

    public LibraryEmptyStateView()
    {
        InitializeComponent();
    }

    public Geometry? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public string PrimaryActionText
    {
        get => GetValue(PrimaryActionTextProperty);
        set => SetValue(PrimaryActionTextProperty, value);
    }

    public ICommand? PrimaryActionCommand
    {
        get => GetValue(PrimaryActionCommandProperty);
        set => SetValue(PrimaryActionCommandProperty, value);
    }

    public ICommand? ImportCommand
    {
        get => GetValue(ImportCommandProperty);
        set => SetValue(ImportCommandProperty, value);
    }

    public ICommand? OpenPacksCommand
    {
        get => GetValue(OpenPacksCommandProperty);
        set => SetValue(OpenPacksCommandProperty, value);
    }
}
