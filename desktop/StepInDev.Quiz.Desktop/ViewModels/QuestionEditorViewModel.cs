using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Services;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record QuestionTypeOption(QuestionType Type, string Label);

public partial class QuestionEditorViewModel : ViewModelBase
{
    private bool _attached;
    private bool _suppressSideEffects;
    private int _committedPoints;
    private int _imagePreviewGeneration;

    private QuestionEditorViewModel(
        QuizEditorViewModel editor,
        Guid id,
        string prompt,
        QuestionType type,
        string acceptedAnswer,
        IReadOnlyList<ChoiceContent> choices,
        int points = QuizLimits.DefaultQuestionPoints,
        string? imageId = null)
    {
        _suppressSideEffects = true;
        Editor = editor;
        Id = id;
        GroupName = id.ToString("N");
        Prompt = prompt;
        Type = type;
        _committedPoints = QuizLimits.NormalizeQuestionPoints(points);
        Points = _committedPoints;
        AddChoices(choices);
        AcceptedAnswer = acceptedAnswer;
        ImageId = imageId;
        _suppressSideEffects = false;

        foreach (var choice in Choices)
        {
            choice.NotifyRadioGroupNameChanged();
        }

        if (!string.IsNullOrWhiteSpace(ImageId))
        {
            _ = LoadImagePreviewAsync(ImageId);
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
        IsJustMoved = false;
        IsImageDragOver = false;
    }

    public QuizEditorViewModel Editor { get; }

    public Guid Id { get; }

    public string GroupName { get; }

    public int DisplayNumber => Editor.Questions.IndexOf(this) + 1;

    public bool HasReadinessIssues { get; private set; }

    [ObservableProperty]
    public partial bool IsJustMoved { get; set; }

    [ObservableProperty]
    public partial bool IsImageDragOver { get; set; }

    internal void NotifyDisplayNumberChanged()
    {
        OnPropertyChanged(nameof(DisplayNumber));
    }

    internal void SetReadinessIssues(IReadOnlyList<QuizIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);

        var hasIssues = issues.Count > 0;
        if (HasReadinessIssues == hasIssues)
        {
            return;
        }

        HasReadinessIssues = hasIssues;
        OnPropertyChanged(nameof(HasReadinessIssues));
    }

    private static readonly QuestionTypeOption[] SharedTypeOptions =
    [
        new(QuestionType.SingleChoice, "Один вариант"),
        new(QuestionType.MultipleChoice, "Несколько вариантов"),
        new(QuestionType.Order, "По порядку"),
        new(QuestionType.Matching, "Соответствие"),
        new(QuestionType.OpenText, "Открытый вопрос")
    ];

    public IReadOnlyList<QuestionTypeOption> TypeOptions { get; } = SharedTypeOptions;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasImage))]
    [NotifyPropertyChangedFor(nameof(ImageToolbarTooltip))]
    [NotifyCanExecuteChangedFor(nameof(RemoveImageCommand))]
    public partial string? ImageId { get; set; }

    [ObservableProperty]
    public partial Bitmap? ImagePreview { get; set; }

    public bool HasImage => !string.IsNullOrWhiteSpace(ImageId);

    public string ImageToolbarTooltip =>
        HasImage ? "Заменить изображение" : "Добавить изображение";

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
    [NotifyPropertyChangedFor(nameof(IsOpenText))]
    [NotifyPropertyChangedFor(nameof(IsChoiceQuestion))]
    [NotifyPropertyChangedFor(nameof(HasChoices))]
    [NotifyPropertyChangedFor(nameof(CanAddMatchingPair))]
    [NotifyPropertyChangedFor(nameof(CanAddChoice))]
    [NotifyPropertyChangedFor(nameof(ChoicesSectionHeader))]
    [NotifyPropertyChangedFor(nameof(AddChoiceTooltip))]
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

    public bool IsOpenText => Type == QuestionType.OpenText;

    public bool IsChoiceQuestion => Type is QuestionType.SingleChoice or QuestionType.MultipleChoice;

    public bool HasChoices =>
        Type is QuestionType.SingleChoice or QuestionType.MultipleChoice or QuestionType.Order or QuestionType.Matching;

    public bool CanAddMatchingPair => IsMatching && Choices.Count < QuizLimits.MaxMatchingPairs;

    public bool CanAddChoice =>
        HasChoices
        && Choices.Count < (IsMatching ? QuizLimits.MaxMatchingPairs : QuizLimits.MaxChoicesPerQuestion);

    public string ChoicesSectionHeader => Type switch
    {
        QuestionType.Order => "Шаги",
        QuestionType.Matching => "Пары",
        _ => "Варианты",
    };

    public string AddChoiceTooltip => Type switch
    {
        QuestionType.Order => "Добавить шаг",
        QuestionType.Matching => "Добавить пару",
        _ => "Добавить вариант",
    };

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

    public static QuestionEditorViewModel FromContent(QuizEditorViewModel editor, QuestionContent content)
    {
        return new QuestionEditorViewModel(
            editor,
            content.Id,
            content.Prompt,
            content.Type,
            content.AcceptedAnswer,
            content.Choices,
            content.Points,
            content.ImageId);
    }

    public QuestionContent ToContent()
    {
        return new QuestionContent(
            Id,
            Prompt ?? string.Empty,
            Type,
            AcceptedAnswer ?? string.Empty,
            Choices.Select(choice => choice.ToContent()).ToList(),
            _committedPoints,
            ImageId);
    }

    internal void ApplyContent(QuestionContent content)
    {
        _suppressSideEffects = true;
        try
        {
            if (!string.Equals(Prompt, content.Prompt, StringComparison.Ordinal))
            {
                Prompt = content.Prompt;
            }

            if (!string.Equals(AcceptedAnswer, content.AcceptedAnswer, StringComparison.Ordinal))
            {
                AcceptedAnswer = content.AcceptedAnswer;
            }

            var points = QuizLimits.NormalizeQuestionPoints(content.Points);
            _committedPoints = points;
            if (Points != points)
            {
                Points = points;
            }

            var typeChanged = Type != content.Type;
            if (typeChanged)
            {
                Type = content.Type;
            }

            if (!string.Equals(ImageId, content.ImageId, StringComparison.Ordinal))
            {
                ImageId = content.ImageId;
                if (string.IsNullOrWhiteSpace(content.ImageId))
                {
                    Interlocked.Increment(ref _imagePreviewGeneration);
                    ImagePreview = null;
                }
                else
                {
                    _ = LoadImagePreviewAsync(content.ImageId);
                }
            }

            ReconcileChoices(content.Choices);
            ApplyChoiceContents(content.Choices);

            if (typeChanged)
            {
                foreach (var choice in Choices)
                {
                    choice.NotifyRadioGroupNameChanged();
                }
            }
        }
        finally
        {
            _suppressSideEffects = false;
        }

        NotifyChoiceAddabilityChanged();
    }

    partial void OnPromptChanged(string value) => NotifyEditedIfActive();

    partial void OnAcceptedAnswerChanged(string value) => NotifyEditedIfActive();

    private void NotifyEditedIfActive()
    {
        if (_suppressSideEffects)
        {
            return;
        }

        Editor.NotifyEdited();
    }

    partial void OnImageIdChanged(string? value)
    {
        OnPropertyChanged(nameof(HasImage));
        if (_suppressSideEffects)
        {
            return;
        }

        Editor.NotifyEdited();
        if (string.IsNullOrWhiteSpace(value))
        {
            Interlocked.Increment(ref _imagePreviewGeneration);
            ImagePreview = null;
            return;
        }

        _ = LoadImagePreviewAsync(value);
    }

    [RelayCommand]
    private async Task AddImageAsync() => await PickAndSetImageAsync();

    [RelayCommand(CanExecute = nameof(HasImage))]
    private void RemoveImage()
    {
        Interlocked.Increment(ref _imagePreviewGeneration);
        ImageId = null;
        ImagePreview = null;
    }

    public async Task SetImageFromFileAsync(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            var length = new FileInfo(path).Length;
            ImageNormalizer.EnsureSourceFileSize(length);
            var raw = await File.ReadAllBytesAsync(path);
            await SetImageFromBytesAsync(raw);
        }
        catch (InvalidQuizException ex)
        {
            await ShellDialogs.ShowMessageAsync("Изображение", ex.Message);
        }
        catch (IOException)
        {
            await ShellDialogs.ShowMessageAsync("Изображение", "Не удалось открыть изображение.");
        }
    }

    public async Task SetImageFromBitmapAsync(Bitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);

        try
        {
            using var stream = new MemoryStream();
            bitmap.Save(stream, PngBitmapEncoderOptions.Default);
            var raw = stream.ToArray();
            ImageNormalizer.EnsureSourceFileSize(raw.Length);
            await SetImageFromBytesAsync(raw);
        }
        catch (InvalidQuizException ex)
        {
            await ShellDialogs.ShowMessageAsync("Изображение", ex.Message);
        }
    }

    private async Task SetImageFromBytesAsync(byte[] raw)
    {
        var normalized = ImageNormalizer.Normalize(raw);
        var info = await Editor.Shell.Services.For<IQuizImageService>().UseAsync(
            service => service.Store(normalized));
        ImageId = info.Id;
        using var stream = new MemoryStream(normalized);
        ImagePreview = new Bitmap(stream);
        Editor.FlashQuestion(this);
    }

    private async Task PickAndSetImageAsync()
    {
        var path = await ShellDialogs.PickOpenImagePathAsync();
        if (path is null)
        {
            return;
        }

        await SetImageFromFileAsync(path);
    }

    private async Task LoadImagePreviewAsync(string imageId)
    {
        var generation = Interlocked.Increment(ref _imagePreviewGeneration);
        try
        {
            var data = await Editor.Shell.Services.For<IQuizImageService>().UseAsync(service => service.GetById(imageId));
            if (generation != _imagePreviewGeneration)
            {
                return;
            }

            if (data is null)
            {
                ImagePreview = null;
                return;
            }

            using var stream = new MemoryStream(data.Data);
            ImagePreview = new Bitmap(stream);
        }
        catch (Exception)
        {
            if (generation == _imagePreviewGeneration)
            {
                ImagePreview = null;
            }
        }
    }

    partial void OnPointsChanged(decimal? value)
    {
        if (_suppressSideEffects)
        {
            return;
        }

        // NumericUpDown clears to null while editing; Assist restores on LostFocus.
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

        if (points == _committedPoints)
        {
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

    /// <summary>
    /// Moves <paramref name="choice"/> so it lands in slot <paramref name="insertIndex"/>
    /// (0 = before the first choice, <see cref="Choices"/>.Count = after the last).
    /// </summary>
    internal void MoveChoice(ChoiceEditorViewModel choice, int insertIndex)
    {
        var from = Choices.IndexOf(choice);
        if (from < 0)
        {
            return;
        }

        var to = Math.Clamp(insertIndex > from ? insertIndex - 1 : insertIndex, 0, Choices.Count - 1);
        if (to == from)
        {
            return;
        }

        Choices.Move(from, to);
        Editor.NotifyEdited();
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
        if (_suppressSideEffects)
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

    private void AddChoices(IReadOnlyList<ChoiceContent> choices)
    {
        foreach (var choice in choices)
        {
            Choices.Add(ChoiceEditorViewModel.FromContent(this, choice));
        }
    }

    private void ReconcileChoices(IReadOnlyList<ChoiceContent> targets)
    {
        var keepIds = targets.Select(choice => choice.Id).ToHashSet();
        for (var i = Choices.Count - 1; i >= 0; i--)
        {
            if (!keepIds.Contains(Choices[i].Id))
            {
                Choices.RemoveAt(i);
            }
        }

        for (var i = 0; i < targets.Count; i++)
        {
            var target = targets[i];
            var existingIndex = IndexOfChoice(target.Id);
            if (existingIndex >= 0)
            {
                if (existingIndex != i)
                {
                    Choices.Move(existingIndex, i);
                }
            }
            else
            {
                Choices.Insert(i, ChoiceEditorViewModel.FromContent(this, target));
            }
        }
    }

    private void ApplyChoiceContents(IReadOnlyList<ChoiceContent> targets)
    {
        if (Type == QuestionType.SingleChoice)
        {
            for (var i = 0; i < targets.Count; i++)
            {
                if (Choices[i].IsCorrect && !targets[i].IsCorrect)
                {
                    Choices[i].ApplyContent(targets[i]);
                }
            }
        }

        for (var i = 0; i < targets.Count; i++)
        {
            Choices[i].ApplyContent(targets[i]);
        }
    }

    private int IndexOfChoice(Guid id)
    {
        for (var i = 0; i < Choices.Count; i++)
        {
            if (Choices[i].Id == id)
            {
                return i;
            }
        }

        return -1;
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
