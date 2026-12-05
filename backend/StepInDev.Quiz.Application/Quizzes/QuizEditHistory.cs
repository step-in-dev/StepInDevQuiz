using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizEditHistory
{
    public const int MaxStackDepth = 50;

    private readonly List<QuizContent> _undo = [];
    private readonly List<QuizContent> _redo = [];

    public QuizEditHistory(QuizContent tip)
    {
        Tip = tip ?? throw new ArgumentNullException(nameof(tip));
    }

    public QuizContent Tip { get; private set; }

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public bool TryPushCheckpoint(QuizContent current)
    {
        ArgumentNullException.ThrowIfNull(current);

        if (SameEditableContent(current, Tip))
        {
            return false;
        }

        PushCapped(_undo, Tip);
        Tip = current;
        _redo.Clear();
        return true;
    }

    public QuizContent? TryUndo(QuizContent current)
    {
        ArgumentNullException.ThrowIfNull(current);

        if (_undo.Count == 0)
        {
            return null;
        }

        var previous = Pop(_undo);
        PushCapped(_redo, current);
        Tip = previous;
        return previous;
    }

    public QuizContent? TryRedo(QuizContent current)
    {
        ArgumentNullException.ThrowIfNull(current);

        if (_redo.Count == 0)
        {
            return null;
        }

        var next = Pop(_redo);
        PushCapped(_undo, current);
        Tip = next;
        return next;
    }

    public void ReplaceTip(QuizContent tip)
    {
        ArgumentNullException.ThrowIfNull(tip);
        Tip = tip;
    }

    public void ResetTo(QuizContent tip)
    {
        ArgumentNullException.ThrowIfNull(tip);
        Tip = tip;
        _undo.Clear();
        _redo.Clear();
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
    }

    public static bool SameEditableContent(QuizContent left, QuizContent right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        // Taking settings are excluded from undo/redo; only title and questions count.
        if (left.Id != right.Id || left.Title != right.Title)
        {
            return false;
        }

        if (left.Questions.Count != right.Questions.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Questions.Count; i++)
        {
            if (!SameQuestion(left.Questions[i], right.Questions[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool SameQuestion(QuestionContent left, QuestionContent right)
    {
        if (left.Id != right.Id
            || left.Prompt != right.Prompt
            || left.Type != right.Type
            || left.AcceptedAnswer != right.AcceptedAnswer
            || left.Points != right.Points
            || left.ImageId != right.ImageId
            || !OpenTextRule.ValuesEqual(left.OpenTextRule, right.OpenTextRule)
            || left.Choices.Count != right.Choices.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Choices.Count; i++)
        {
            var a = left.Choices[i];
            var b = right.Choices[i];
            if (a.Id != b.Id || a.Text != b.Text || a.IsCorrect != b.IsCorrect || a.Match != b.Match)
            {
                return false;
            }
        }

        return true;
    }

    private static void PushCapped(List<QuizContent> stack, QuizContent content)
    {
        stack.Add(content);
        if (stack.Count > MaxStackDepth)
        {
            stack.RemoveAt(0);
        }
    }

    private static QuizContent Pop(List<QuizContent> stack)
    {
        var index = stack.Count - 1;
        var content = stack[index];
        stack.RemoveAt(index);
        return content;
    }
}
