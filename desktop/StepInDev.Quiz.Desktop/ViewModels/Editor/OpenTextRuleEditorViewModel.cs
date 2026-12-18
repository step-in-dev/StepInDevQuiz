using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record OpenTextModeOption(OpenTextMode Mode, string Label);

public sealed partial class OpenTextRuleEditorViewModel : ViewModelBase
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    private static readonly OpenTextModeOption[] SharedModeOptions =
    [
        new(OpenTextMode.Text, "Текст"),
        new(OpenTextMode.Numeric, "Число"),
        new(OpenTextMode.ProgramOutput, "Вывод программы")
    ];

    private bool _suppress;
    private decimal? _tolerance;
    private readonly Action _onEdited;

    public OpenTextRuleEditorViewModel(Action onEdited)
    {
        _onEdited = onEdited;
        AdditionalAnswers.CollectionChanged += OnAdditionalAnswersChanged;
    }

    public IReadOnlyList<OpenTextModeOption> ModeOptions { get; } = SharedModeOptions;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedModeOption))]
    [NotifyPropertyChangedFor(nameof(IsMultiline))]
    [NotifyPropertyChangedFor(nameof(ShowCaseSensitive))]
    [NotifyPropertyChangedFor(nameof(ShowNumeric))]
    [NotifyPropertyChangedFor(nameof(ShowIgnoreWhitespace))]
    [NotifyPropertyChangedFor(nameof(ToleranceHintText))]
    public partial OpenTextMode Mode { get; set; } = OpenTextMode.Text;

    public OpenTextModeOption SelectedModeOption
    {
        get => ModeOptions.First(option => option.Mode == Mode);
        set
        {
            if (value is not null)
            {
                Mode = value.Mode;
            }
        }
    }

    [ObservableProperty]
    public partial bool CaseSensitive { get; set; }

    [ObservableProperty]
    public partial bool IgnoreWhitespace { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToleranceHintText))]
    public partial string NumericToleranceText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToleranceHintText))]
    public partial string PrimaryAnswer { get; set; } = string.Empty;

    public ObservableCollection<OpenTextAcceptedAnswerItemViewModel> AdditionalAnswers { get; } = [];

    public bool IsMultiline => Mode == OpenTextMode.ProgramOutput;

    public bool ShowCaseSensitive => Mode == OpenTextMode.Text;

    public bool ShowNumeric => Mode == OpenTextMode.Numeric;

    public bool ShowIgnoreWhitespace => Mode == OpenTextMode.ProgramOutput;

    public bool CanAddVariant => AdditionalAnswers.Count < QuizLimits.MaxAdditionalAcceptedAnswers;

    public string SectionHeader => AdditionalAnswers.Count == 0 ? "Верный ответ" : "Верные ответы";

    public string ToleranceHintText => BuildToleranceHint();

    public void LoadFrom(OpenTextRule? rule)
    {
        _suppress = true;
        try
        {
            Mode = rule?.Mode ?? OpenTextMode.Text;
            CaseSensitive = rule?.CaseSensitive == true;
            IgnoreWhitespace = rule?.IgnoreWhitespace == true;
            NumericToleranceText = rule?.NumericTolerance is decimal tolerance
                ? tolerance.ToString(Russian)
                : string.Empty;
            _tolerance = rule?.NumericTolerance;
            AdditionalAnswers.Clear();
            foreach (var extra in rule?.AdditionalAcceptedAnswers ?? [])
            {
                AdditionalAnswers.Add(new OpenTextAcceptedAnswerItemViewModel(this, extra));
            }
        }
        finally
        {
            _suppress = false;
            NotifyDerived();
        }
    }

    public OpenTextRule? ToRule()
    {
        var extras = AdditionalAnswers.Select(item => item.Text ?? string.Empty).ToList();
        return new OpenTextRule(
            Mode,
            CaseSensitive,
            IgnoreWhitespace,
            _tolerance,
            extras.Count == 0 ? null : extras).NormalizeForStorage();
    }

    public bool TryAddAcceptedAnswer(string answer)
    {
        var rule = ToRule();
        if (!OpenTextMatcher.TryPrepareAcceptedAnswer(answer, rule, out var canonical))
        {
            return false;
        }

        if (OpenTextMatcher.IsSingleKeyMatch(canonical, PrimaryAnswer, rule))
        {
            return false;
        }

        if (AdditionalAnswers.Any(extra => OpenTextMatcher.IsSingleKeyMatch(canonical, extra.Text, rule)))
        {
            return false;
        }

        if (AdditionalAnswers.Count >= QuizLimits.MaxAdditionalAcceptedAnswers)
        {
            return false;
        }

        _suppress = true;
        try
        {
            AdditionalAnswers.Add(new OpenTextAcceptedAnswerItemViewModel(this, canonical));
        }
        finally
        {
            _suppress = false;
            NotifyDerived();
        }

        return true;
    }

    [RelayCommand(CanExecute = nameof(CanAddVariant))]
    private void AddVariant()
    {
        if (!CanAddVariant)
        {
            return;
        }

        AdditionalAnswers.Add(new OpenTextAcceptedAnswerItemViewModel(this, string.Empty));
        NotifyEdited();
    }

    [RelayCommand]
    private void RemoveVariant(OpenTextAcceptedAnswerItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        AdditionalAnswers.Remove(item);
        NotifyEdited();
    }

    internal void NotifyItemEdited() => NotifyEdited();

    partial void OnModeChanged(OpenTextMode value)
    {
        foreach (var item in AdditionalAnswers)
        {
            item.NotifyMultilineChanged();
        }

        NotifyEdited();
    }

    partial void OnCaseSensitiveChanged(bool value) => NotifyEdited();

    partial void OnIgnoreWhitespaceChanged(bool value) => NotifyEdited();

    partial void OnNumericToleranceTextChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            _tolerance = null;
        }
        else if (TryParseTolerance(value, out var parsed))
        {
            _tolerance = parsed;
        }

        NotifyEdited();
    }

    private static bool TryParseTolerance(string text, out decimal tolerance) =>
        OpenTextMatcher.TryParseNumber(text, out tolerance) && tolerance >= 0m;

    private void OnAdditionalAnswersChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        NotifyDerived();

    private void NotifyDerived()
    {
        OnPropertyChanged(nameof(SectionHeader));
        OnPropertyChanged(nameof(CanAddVariant));
        AddVariantCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(SelectedModeOption));
        OnPropertyChanged(nameof(IsMultiline));
        OnPropertyChanged(nameof(ShowCaseSensitive));
        OnPropertyChanged(nameof(ShowNumeric));
        OnPropertyChanged(nameof(ShowIgnoreWhitespace));
        OnPropertyChanged(nameof(ToleranceHintText));
    }

    private void NotifyEdited()
    {
        if (_suppress)
        {
            return;
        }

        NotifyDerived();
        _onEdited();
    }

    private string BuildToleranceHint()
    {
        if (Mode != OpenTextMode.Numeric)
        {
            return string.Empty;
        }

        if (string.IsNullOrWhiteSpace(NumericToleranceText))
        {
            return string.Empty;
        }

        if (!TryParseTolerance(NumericToleranceText, out var tolerance))
        {
            return _tolerance is decimal kept
                ? $"Укажите неотрицательное число — точка и запятая равнозначны. Пока сохранено ± {kept.ToString(Russian)}."
                : "Укажите неотрицательное число — точка и запятая равнозначны. Пока ответ проверяется точно.";
        }

        if (!OpenTextMatcher.TryParseNumber(PrimaryAnswer, out var expected))
        {
            return string.Empty;
        }

        try
        {
            var from = (expected - tolerance).ToString(Russian);
            var to = (expected + tolerance).ToString(Russian);
            return $"Зачтутся значения от {from} до {to} (точка и запятая равнозначны)";
        }
        catch (OverflowException)
        {
            return string.Empty;
        }
    }
}
