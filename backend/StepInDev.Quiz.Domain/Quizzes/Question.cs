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

    public int Order { get; private set; }

    public IReadOnlyList<Choice> Choices => _choices;

    public static Question Create(
        Guid id,
        string prompt,
        QuestionType type,
        string acceptedAnswer,
        IReadOnlyList<Choice> choices,
        int points = QuizLimits.DefaultQuestionPoints,
        string? imageId = null)
    {
        if (id == Guid.Empty)
        {
            throw new InvalidQuizException("Нужен идентификатор вопроса.");
        }

        ArgumentNullException.ThrowIfNull(choices);

        var question = new Question
        {
            Id = id,
            Prompt = prompt ?? string.Empty,
            Type = type,
            AcceptedAnswer = acceptedAnswer ?? string.Empty,
            Points = points,
            ImageId = NormalizeImageId(imageId)
        };
        question.ReplaceChoices(choices);
        return question;
    }

    internal void ReplaceWith(Question incoming, int order)
    {
        Prompt = incoming.Prompt;
        Type = incoming.Type;
        AcceptedAnswer = incoming.AcceptedAnswer;
        Points = incoming.Points;
        ImageId = incoming.ImageId;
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
