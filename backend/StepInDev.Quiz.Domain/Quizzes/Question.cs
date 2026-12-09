namespace StepInDev.Quiz.Domain.Quizzes;

public sealed class Question
{
    private readonly List<Choice> _choices = [];

    private Question()
    {
    }

    public Guid Id { get; private set; }

    public string Prompt { get; private set; } = string.Empty;

    public QuestionType Type { get; private set; } = QuestionType.SingleChoice;

    public string AcceptedAnswer { get; private set; } = string.Empty;

    public int Points { get; private set; } = QuizLimits.DefaultQuestionPoints;

    public string? ImageId { get; private set; }

    public OpenTextRule? OpenTextRule { get; private set; }

    public int Order { get; private set; }

    public IReadOnlyList<Choice> Choices => _choices;

    public static Question Create(
        Guid id,
        string prompt,
        QuestionType type,
        string acceptedAnswer,
        IReadOnlyList<Choice> choices,
        QuestionOptions? options = null)
    {
        if (id == Guid.Empty)
        {
            throw new InvalidQuizException("Нужен идентификатор вопроса.");
        }

        ArgumentNullException.ThrowIfNull(choices);

        var points = options?.Points ?? QuizLimits.DefaultQuestionPoints;
        var imageId = options?.ImageId;
        var openTextRule = options?.OpenTextRule;

        var question = new Question
        {
            Id = id,
            Prompt = prompt ?? string.Empty,
            Type = type,
            AcceptedAnswer = acceptedAnswer ?? string.Empty,
            Points = points,
            ImageId = NormalizeImageId(imageId),
            OpenTextRule = openTextRule?.NormalizeForStorage()
        };
        question.ReplaceChoices(choices);
        return question;
    }

    public bool TryAddAcceptedAnswer(string answer)
    {
        if (Type != QuestionType.OpenText)
        {
            return false;
        }

        if (!OpenTextMatcher.TryPrepareAcceptedAnswer(answer, OpenTextRule, out var canonical))
        {
            return false;
        }

        if (OpenTextMatcher.IsSingleKeyMatch(canonical, AcceptedAnswer, OpenTextRule))
        {
            return false;
        }

        var extras = OpenTextRule?.AdditionalAcceptedAnswers;
        if (extras is not null)
        {
            if (extras.Count >= QuizLimits.MaxAdditionalAcceptedAnswers)
            {
                return false;
            }

            if (extras.Any(extra => OpenTextMatcher.IsSingleKeyMatch(canonical, extra, OpenTextRule)))
            {
                return false;
            }
        }

        var next = extras is null ? new List<string>() : extras.ToList();
        next.Add(canonical);
        var current = OpenTextRule ?? new OpenTextRule();
        OpenTextRule = current with { AdditionalAcceptedAnswers = next };
        return true;
    }

    internal void ReplaceWith(Question incoming, int order)
    {
        Prompt = incoming.Prompt;
        Type = incoming.Type;
        AcceptedAnswer = incoming.AcceptedAnswer;
        Points = incoming.Points;
        ImageId = incoming.ImageId;
        OpenTextRule = incoming.OpenTextRule;
        Order = order;
        ReplaceChoices(incoming.Choices);
    }

    private static string? NormalizeImageId(string? imageId)
    {
        if (string.IsNullOrWhiteSpace(imageId))
        {
            return null;
        }

        return imageId;
    }

    internal void SetOrder(int order)
    {
        Order = order;
    }

    private void ReplaceChoices(IReadOnlyList<Choice> incoming)
    {
        var incomingIds = incoming.Select(choice => choice.Id).ToHashSet();
        _choices.RemoveAll(choice => !incomingIds.Contains(choice.Id));

        var existingById = _choices.ToDictionary(choice => choice.Id);
        var next = new List<Choice>(incoming.Count);
        var order = 0;
        foreach (var incomingChoice in incoming)
        {
            if (existingById.TryGetValue(incomingChoice.Id, out var existing))
            {
                existing.ReplaceWith(incomingChoice, order);
                next.Add(existing);
            }
            else
            {
                incomingChoice.SetOrder(order);
                next.Add(incomingChoice);
            }

            order++;
        }

        OrderedCollection.Sync(_choices, next);
    }
}
