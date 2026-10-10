using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace StepInDev.Quiz.Desktop.Views;

public sealed class FolderPickOption
{
    public FolderPickOption(Guid? folderId, string name)
    {
        FolderId = folderId;
        Name = name;
    }

    public Guid? FolderId { get; }

    public string Name { get; }
}

public partial class FolderPickWindow : Window
{
    public FolderPickWindow()
    {
        InitializeComponent();
    }

    public ObservableCollection<FolderPickOption> Options { get; } = [];

    public FolderPickOption? InitialSelection { get; set; }

    public FolderPickOption? Result { get; private set; }

    public bool Accepted { get; private set; }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        DataContext = this;
        OptionsList.SelectedItem = InitialSelection ?? (Options.Count > 0 ? Options[0] : null);
    }

    private void OnOkClick(object? sender, RoutedEventArgs e) => Accept();

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Accepted = false;
        Result = null;
        Close(null);
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e) => Accept();

    private void Accept()
    {
        if (OptionsList.SelectedItem is not FolderPickOption selected)
        {
            return;
        }

        Accepted = true;
        Result = selected;
        Close(Result);
    }
}
