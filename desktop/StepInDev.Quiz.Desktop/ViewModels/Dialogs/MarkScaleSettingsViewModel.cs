using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class MarkScaleSettingsViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;

    public MarkScaleSettingsViewModel(MainViewModel shell)
    {
        _shell = shell;
        Scales.CollectionChanged += OnScalesCollectionChanged;
    }

    public Action? CloseRequested { get; set; }

    /// <summary>Test seam for confirmation dialogs.</summary>
    internal Func<string, string, Task<bool>> ConfirmAsync { get; set; } = ShellDialogs.ConfirmAsync;

    public ObservableCollection<MarkScaleEditorViewModel> Scales { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveSelectedScaleCommand))]
    [NotifyPropertyChangedFor(nameof(HasSelectedScale))]
    [NotifyPropertyChangedFor(nameof(HasNoScales))]
    public partial MarkScaleEditorViewModel? SelectedScale { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public bool HasSelectedScale => SelectedScale is not null;

    public bool HasNoScales => Scales.Count == 0;

    public async Task LoadAsync()
    {
        try
        {
            var scales = await _shell.Services.For<IMarkScaleService>().UseAsync(service => service.List());
            ApplyScales(scales);
            Status = string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private void AddScale()
    {
        var name = NextNewScaleName();
        var editor = new MarkScaleEditorViewModel(Guid.NewGuid(), name, MarkScale.StarterBands);
        Scales.Add(editor);
        SelectedScale = editor;
        Status = string.Empty;
        OnPropertyChanged(nameof(HasNoScales));
    }

    [RelayCommand(CanExecute = nameof(CanRemoveSelectedScale))]
    private async Task RemoveSelectedScaleAsync()
    {
        if (SelectedScale is null)
        {
            return;
        }

        var scale = SelectedScale;
        if (!await ConfirmRemovalIfInUseAsync(scale))
        {
            return;
        }

        var index = Scales.IndexOf(scale);
        Scales.Remove(scale);
        SelectedScale = Scales.Count == 0
            ? null
            : Scales[Math.Clamp(index, 0, Scales.Count - 1)];
        Status = string.Empty;
        OnPropertyChanged(nameof(HasNoScales));
    }

    private async Task<bool> ConfirmRemovalIfInUseAsync(MarkScaleEditorViewModel scale)
    {
        if (!scale.ExistsInStore)
        {
            return true;
        }

        try
        {
            var usage = await _shell.Services.For<IMarkScaleService>().UseAsync(
                service => service.CountQuizzesUsing(scale.Id));
            if (usage <= 0)
            {
                return true;
            }

            var message =
                $"Шкала используется в {usage} {QuizWord(usage)}. После удаления у них будет „Без шкалы“.";
            return await ConfirmAsync("Удалить шкалу?", message);
        }
        catch (Exception ex)
        {
            Status = ex.Message;
            return false;
        }
    }

    private bool CanRemoveSelectedScale() => SelectedScale is not null;

    [RelayCommand]
    private async Task SaveAsync()
    {
        try
        {
            foreach (var scale in Scales)
            {
                if (!scale.TryValidate(out var error))
                {
                    SelectedScale = scale;
                    Status = error ?? "Проверьте шкалу.";
                    return;
                }
            }

            var contents = Scales.Select(scale => scale.ToContent()).ToList();
            await _shell.Services.For<IMarkScaleService>().UseAsync(service => service.SaveLibrary(contents));
            await _shell.ReloadMarkScalesAsync();
            CloseRequested?.Invoke();
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        CloseRequested?.Invoke();
    }

    private void ApplyScales(IReadOnlyList<MarkScaleContent> scales)
    {
        ClearScales();
        foreach (var scale in scales)
        {
            Scales.Add(new MarkScaleEditorViewModel(scale));
        }

        SelectedScale = Scales.FirstOrDefault();
        OnPropertyChanged(nameof(HasNoScales));
    }

    private void ClearScales()
    {
        foreach (var scale in Scales)
        {
            scale.PropertyChanged -= OnScalePropertyChanged;
        }

        Scales.Clear();
        SelectedScale = null;
    }

    private void OnScalesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (MarkScaleEditorViewModel scale in e.OldItems)
            {
                scale.PropertyChanged -= OnScalePropertyChanged;
            }
        }

        if (e.NewItems is not null)
        {
            foreach (MarkScaleEditorViewModel scale in e.NewItems)
            {
                scale.PropertyChanged += OnScalePropertyChanged;
            }
        }

        OnPropertyChanged(nameof(HasNoScales));
        RemoveSelectedScaleCommand.NotifyCanExecuteChanged();
    }

    private void OnScalePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MarkScaleEditorViewModel.Name)
            or nameof(MarkScaleEditorViewModel.DisplayName))
        {
            // Refresh list display bindings that depend on DisplayName.
            OnPropertyChanged(nameof(Scales));
        }
    }

    private string NextNewScaleName()
    {
        const string baseName = "Новая шкала";
        var existing = Scales
            .Select(scale => scale.Name?.Trim() ?? string.Empty)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!existing.Contains(baseName))
        {
            return baseName;
        }

        for (var n = 2; n < 10_000; n++)
        {
            var candidate = $"{baseName} {n}";
            if (!existing.Contains(candidate))
            {
                return candidate;
            }
        }

        return $"{baseName} {Guid.NewGuid():N}";
    }

    private static string QuizWord(int count)
    {
        var mod100 = count % 100;
        var mod10 = count % 10;
        if (mod100 is >= 11 and <= 14)
        {
            return "тестах";
        }

        return mod10 switch
        {
            1 => "тесте",
            2 or 3 or 4 => "тестах",
            _ => "тестах"
        };
    }
}
