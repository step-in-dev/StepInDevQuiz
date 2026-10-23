using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record QuestionTypeOption(QuestionType Type, string Label);

public partial class QuestionEditorViewModel : ViewModelBase
{
    private bool _attached;
    private bool _isConstructing;
    private int _committedPoints;

    private QuestionEditorViewModel(
        QuizEditorViewModel editor,
        Guid id,
        string prompt,
        QuestionType type,
        string acceptedAnswer,
        IReadOnlyList<ChoiceDraft> choices,
        int points = QuizLimits.DefaultQuestionPoints)
    {
        _isConstructing = true;
        Editor = editor;
        Id = id;
        GroupName = id.ToString("N");
        Prompt = prompt;
        Type = type;
        _committedPoints = QuizLimits.NormalizeQuestionPoints(points);
        Points = _committedPoints;
        AddChoices(choices);
        AcceptedAnswer = acceptedAnswer;
        _isConstructing = false;

        foreach (var choice in Choices)
        {
            choice.NotifyRadioGroupNameChanged();
        }
    }

    internal void Attach()
    {
        if (_attached)
        {
            return;
        }

        Choices.CollectionChanged += OnChoicesCollectionChanged;
        _attached = true;
    }

    internal void Detach()
    {
        if (!_attached)
        {
            return;
        }

        Choices.CollectionChanged -= OnChoicesCollectionChanged;
        _attached = false;
    }

    public QuizEditorViewModel Editor { get; }

    public Guid Id { get; }

    public string GroupName { get; }

    public int DisplayNumber => Editor.Questions.IndexOf(this) + 1;

    public bool HasReadinessIssues { get; private set; }

    public string? ReadinessTooltip { get; private set; }

    internal void NotifyDisplayNumberChanged()
    {
        OnPropertyChanged(nameof(DisplayNumber));
    }

    internal void SetReadinessIssues(IReadOnlyList<QuizIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);

        var hasIssues = issues.Count > 0;
        var tooltip = hasIssues
            ? string.Join('\n', issues.Select(issue => issue.Message))
            : null;

        if (HasReadinessIssues != hasIssues)
        {
            HasReadinessIssues = hasIssues;
            OnPropertyChanged(nameof(HasReadinessIssues));
        }

        if (ReadinessTooltip != tooltip)
        {
            ReadinessTooltip = tooltip;
            OnPropertyChanged(nameof(ReadinessTooltip));
        }
    }

    public IReadOnlyList<QuestionTypeOption> TypeOptions { get; } =
    [
        new(QuestionType.SingleChoice, "Один вариант"),
        new(QuestionType.MultipleChoice, "Несколько вариантов"),
        new(QuestionType.Order, "По порядку"),
        new(QuestionType.Matching, "Соответствие"),
        new(QuestionType.OpenText, "Открытый вопрос")
    ];

    [ObservableProperty]
    public partial string Prompt { get; set; }

    [ObservableProperty]
    public partial string AcceptedAnswer { get; set; }

    [ObservableProperty]
    public partial decimal? Points { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedTypeOption))]
    [NotifyPropertyChangedFor(nameof(IsSingleChoice))]
    [NotifyPropertyChangedFor(nameof(IsMultipleChoice))]
    [NotifyPropertyChangedFor(nameof(IsOrder))]
    [NotifyPropertyChangedFor(nameof(IsMatching))]
    [NotifyPropertyChangedFor(nameof(TextColumnSpan))]
    [NotifyPropertyChangedFor(nameof(IsOpenText))]
    [NotifyPropertyChangedFor(nameof(IsChoiceQuestion))]
    [NotifyPropertyChangedFor(nameof(HasChoices))]
    [NotifyPropertyChangedFor(nameof(CanAddMatchingPair))]
    [NotifyPropertyChangedFor(nameof(CanAddChoice))]
    public partial QuestionType Type { get; set; }

    public QuestionTypeOption SelectedTypeOption
    {
        get => TypeOptions.First(option => option.Type == Type);
        set
        {
            if (value is not null)
            {
                Type = value.Type;
            }
        }
    }

    public bool IsSingleChoice => Type == QuestionType.SingleChoice;

    public bool IsMultipleChoice => Type == QuestionType.MultipleChoice;

    public bool IsOrder => Type == QuestionType.Order;

    public bool IsMatching => Type == QuestionType.Matching;

    public int TextColumnSpan => IsMatching ? 1 : 2;

    public bool IsOpenText => Type == QuestionType.OpenText;

    public bool IsChoiceQuestion => Type is QuestionType.SingleChoice or QuestionType.MultipleChoice;

    public bool HasChoices =>
        Type is QuestionType.SingleChoice or QuestionType.MultipleChoice or QuestionType.Order or QuestionType.Matching;

    public bool CanAddMatchingPair => IsMatching && Choices.Count < QuizLimits.MaxMatchingPairs;

    public bool CanAddChoice =>
        HasChoices
        && Choices.Count < (IsMatching ? QuizLimits.MaxMatchingPairs : QuizLimits.MaxChoicesPerQuestion);

    public ObservableCollection<ChoiceEditorViewModel> Choices { get; } = [];

    public static QuestionEditorViewModel CreateNew(QuizEditorViewModel editor)
    {
        var question = new QuestionEditorViewModel(
            editor,
            Guid.NewGuid(),
            string.Empty,
            QuestionType.SingleChoice,
            string.Empty,
            []);
        question.Choices.Add(ChoiceEditorViewModel.CreateNew(question));
        question.Choices.Add(ChoiceEditorViewModel.CreateNew(question));
        return question;
    }

    public static QuestionEditorViewModel FromDraft(QuizEditorViewModel editor, QuestionDraft draft)
    {
        return new QuestionEditorViewModel(
            editor,
            draft.Id,
            draft.Prompt,
            draft.Type,
            draft.AcceptedAnswer,
            draft.Choices,
            draft.Points);
    }

    public QuestionDraft ToDraft()
    {
        return new QuestionDraft(
            Id,
            Prompt ?? string.Empty,
            Type,
            AcceptedAnswer ?? string.Empty,
            Choices.Select(choice => choice.ToDraft()).ToList(),
            _committedPoints);
    }

    partial void OnPromptChanged(string value) => Editor.NotifyEdited();

    partial void OnAcceptedAnswerChanged(string value) => Editor.NotifyEdited();

    partial void OnPointsChanged(decimal? value)
    {
        if (_isConstructing)
        {
            return;
        }

        // NumericUpDown clears to null while editing; do not clamp/persist mid-edit.
        if (value is null)
        {
            return;
        }

        var points = (int)value.Value;
        if (points < QuizLimits.MinQuestionPoints)
        {
            Points = QuizLimits.MinQuestionPoints;
            return;
        }

        if (points > QuizLimits.MaxQuestionPoints)
        {
            Points = QuizLimits.MaxQuestionPoints;
            return;
        }

        _committedPoints = points;
        Editor.NotifyEdited();
    }

    [RelayCommand(CanExecute = nameof(CanAddChoice))]
    private void AddChoice()
    {
        if (!CanAddChoice)
        {
            return;
        }

        Choices.Add(ChoiceEditorViewModel.CreateNew(this));
        NotifyChoiceAddabilityChanged();
        Editor.NotifyEdited();
    }

    [RelayCommand]
    private void RemoveChoice(ChoiceEditorViewModel? choice)
    {
        if (choice is not null)
        {
            Choices.Remove(choice);
            NotifyChoiceAddabilityChanged();
            Editor.NotifyEdited();
        }
    }

    [RelayCommand]
    private void MoveChoiceUp(ChoiceEditorViewModel? choice)
    {
        if (choice is null)
        {
            return;
        }

        var index = Choices.IndexOf(choice);
        if (index > 0)
        {
            Choices.Move(index, index - 1);
            Editor.NotifyEdited();
        }
    }

    [RelayCommand]
    private void MoveChoiceDown(ChoiceEditorViewModel? choice)
    {
        if (choice is null)
        {
            return;
        }

        var index = Choices.IndexOf(choice);
        if (index >= 0 && index < Choices.Count - 1)
        {
            Choices.Move(index, index + 1);
            Editor.NotifyEdited();
        }
    }

    private void OnChoicesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        NotifyChoiceAddabilityChanged();
    }

    internal void SelectCorrect(ChoiceEditorViewModel selected)
    {
        if (Type != QuestionType.SingleChoice)
        {
            return;
        }

        foreach (var choice in Choices)
        {
            var isSelected = ReferenceEquals(choice, selected);
            if (choice.IsCorrect != isSelected)
            {
                choice.IsCorrect = isSelected;
            }
        }
    }

    partial void OnTypeChanged(QuestionType value)
    {
        if (_isConstructing)
        {
            return;
        }

        if (value == QuestionType.OpenText)
        {
            Choices.Clear();
            NotifyChoiceAddabilityChanged();
            Editor.NotifyEdited();
            return;
        }

        AcceptedAnswer = string.Empty;

        if (value != QuestionType.Matching)
        {
            ClearMatches();
        }

        if (value == QuestionType.Order)
        {
            ClearCorrectMarks();
            EnsureOrderStepCount();
        }
        else if (value == QuestionType.Matching)
        {
            ClearCorrectMarks();
            EnsureMatchingPairCount();
        }
        else if (value == QuestionType.SingleChoice)
        {
            CollapseToSingleCorrectChoice();
        }

        foreach (var choice in Choices)
        {
            choice.NotifyRadioGroupNameChanged();
        }

        NotifyChoiceAddabilityChanged();
        Editor.NotifyEdited();
    }

    private void ClearCorrectMarks()
    {
        foreach (var choice in Choices)
        {
            if (choice.IsCorrect)
            {
                choice.IsCorrect = false;
            }
        }
    }

    private void ClearMatches()
    {
        foreach (var choice in Choices)
        {
            if (choice.Match.Length > 0)
            {
                choice.Match = string.Empty;
            }
        }
    }

    private void EnsureMatchingPairCount()
    {
        while (Choices.Count < QuizLimits.MinMatchingPairs)
        {
            Choices.Add(ChoiceEditorViewModel.CreateNew(this));
        }

        while (Choices.Count > QuizLimits.MaxMatchingPairs)
        {
            Choices.RemoveAt(Choices.Count - 1);
        }

        NotifyChoiceAddabilityChanged();
    }

    private void NotifyChoiceAddabilityChanged()
    {
        OnPropertyChanged(nameof(CanAddMatchingPair));
        OnPropertyChanged(nameof(CanAddChoice));
        AddChoiceCommand.NotifyCanExecuteChanged();
    }

    private void AddChoices(IReadOnlyList<ChoiceDraft> choices)
    {
        foreach (var choice in choices)
        {
            Choices.Add(ChoiceEditorViewModel.FromDraft(this, choice));
        }
    }

    private void EnsureOrderStepCount()
    {
        while (Choices.Count < QuizLimits.MinOrderSteps)
        {
            Choices.Add(ChoiceEditorViewModel.CreateNew(this));
        }

        while (Choices.Count > QuizLimits.MaxChoicesPerQuestion)
        {
            Choices.RemoveAt(Choices.Count - 1);
        }

        NotifyChoiceAddabilityChanged();
    }

    private void CollapseToSingleCorrectChoice()
    {
        var kept = false;
        foreach (var choice in Choices)
        {
            if (!choice.IsCorrect)
            {
                continue;
            }

            if (kept)
            {
                choice.IsCorrect = false;
            }
            else
            {
                kept = true;
            }
        }
    }
}
