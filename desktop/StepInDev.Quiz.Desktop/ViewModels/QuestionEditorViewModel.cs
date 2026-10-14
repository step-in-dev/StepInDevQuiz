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

    private QuestionEditorViewModel(
        QuizEditorViewModel editor,
        Guid id,
        string prompt,
        QuestionType type,
        string acceptedAnswer,
        IReadOnlyList<ChoiceDraft> choices)
    {
        _isConstructing = true;
        Editor = editor;
        Id = id;
        GroupName = id.ToString("N");
        Prompt = prompt;
        Type = type;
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

    internal void NotifyDisplayNumberChanged()
    {
        OnPropertyChanged(nameof(DisplayNumber));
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

    public bool CanAddMatchingPair => IsMatching && Choices.Count < 5;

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
            draft.Choices);
    }

    public QuestionDraft ToDraft()
    {
        return new QuestionDraft(
            Id,
            Prompt ?? string.Empty,
            Type,
            AcceptedAnswer ?? string.Empty,
            Choices.Select(choice => choice.ToDraft()).ToList());
    }

    partial void OnPromptChanged(string value) => Editor.NotifyEdited();

    partial void OnAcceptedAnswerChanged(string value) => Editor.NotifyEdited();

    [RelayCommand]
    private void AddChoice()
    {
        if (Type == QuestionType.Matching && Choices.Count >= 5)
        {
            return;
        }

        Choices.Add(ChoiceEditorViewModel.CreateNew(this));
        OnPropertyChanged(nameof(CanAddMatchingPair));
        Editor.NotifyEdited();
    }

    [RelayCommand]
    private void RemoveChoice(ChoiceEditorViewModel? choice)
    {
        if (choice is not null)
        {
            Choices.Remove(choice);
            OnPropertyChanged(nameof(CanAddMatchingPair));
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
        OnPropertyChanged(nameof(CanAddMatchingPair));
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
        while (Choices.Count < 3)
        {
            Choices.Add(ChoiceEditorViewModel.CreateNew(this));
        }

        while (Choices.Count > 5)
        {
            Choices.RemoveAt(Choices.Count - 1);
        }

        OnPropertyChanged(nameof(CanAddMatchingPair));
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
        while (Choices.Count < 3)
        {
            Choices.Add(ChoiceEditorViewModel.CreateNew(this));
        }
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
