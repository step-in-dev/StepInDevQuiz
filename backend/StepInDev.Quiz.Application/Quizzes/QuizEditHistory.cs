namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizEditHistory
{
    public const int MaxStackDepth = 50;

    private readonly List<QuizDraft> _undo = [];
    private readonly List<QuizDraft> _redo = [];

    public QuizEditHistory(QuizDraft tip)
    {
        Tip = tip ?? throw new ArgumentNullException(nameof(tip));
    }

    public QuizDraft Tip { get; private set; }

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public bool TryPushCheckpoint(QuizDraft current)
    {
        ArgumentNullException.ThrowIfNull(current);

        if (SameContent(current, Tip))
        {
            return false;
        }

        PushCapped(_undo, Tip);
        Tip = current;
        _redo.Clear();
        return true;
    }

    public QuizDraft? TryUndo(QuizDraft current)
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

    public QuizDraft? TryRedo(QuizDraft current)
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

    public void ResetTo(QuizDraft tip)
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

    public static bool SameContent(QuizDraft left, QuizDraft right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        if (left.Id != right.Id
            || left.Title != right.Title
            || left.OverrideTakingSettings != right.OverrideTakingSettings
            || left.CollectStudentInfo != right.CollectStudentInfo
            || left.TimeLimitMinutes != right.TimeLimitMinutes)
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

    private static bool SameQuestion(QuestionDraft left, QuestionDraft right)
    {
        if (left.Id != right.Id
            || left.Prompt != right.Prompt
            || left.Type != right.Type
            || left.AcceptedAnswer != right.AcceptedAnswer
            || left.Points != right.Points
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

    private static void PushCapped(List<QuizDraft> stack, QuizDraft draft)
    {
        stack.Add(draft);
        if (stack.Count > MaxStackDepth)
        {
            stack.RemoveAt(0);
        }
    }

    private static QuizDraft Pop(List<QuizDraft> stack)
    {
        var index = stack.Count - 1;
        var draft = stack[index];
        stack.RemoveAt(index);
        return draft;
    }
}
