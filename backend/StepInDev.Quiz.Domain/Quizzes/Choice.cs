namespace StepInDev.Quiz.Domain.Quizzes;

public sealed class Choice
{
    private Choice()
    {
    }

    public Guid Id { get; private set; }

    public string Text { get; private set; } = string.Empty;

    public string Match { get; private set; } = string.Empty;

    public bool IsCorrect { get; private set; }

    public int Order { get; private set; }

    public static Choice Create(Guid id, string text, bool isCorrect, string match = "")
    {
        if (id == Guid.Empty)
        {
            throw new InvalidQuizException("Нужен идентификатор варианта.");
        }

        return new Choice
        {
            Id = id,
            Text = text ?? string.Empty,
            Match = match ?? string.Empty,
            IsCorrect = isCorrect
        };
    }

    internal void ReplaceWith(Choice incoming, int order)
    {
        Text = incoming.Text;
        Match = incoming.Match;
        IsCorrect = incoming.IsCorrect;
        Order = order;
    }

    internal void SetOrder(int order)
    {
        Order = order;
    }
}
