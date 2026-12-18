using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Quizzes;

internal static class StudentContent
{
    public static List<StudentQuestion> BuildCanonicalQuestions(
        QuizAggregate quiz,
        IReadOnlyDictionary<string, QuizImageMetadata>? images = null)
    {
        ArgumentNullException.ThrowIfNull(quiz);

        return quiz.Questions
            .OrderBy(question => question.Order)
            .Select(question => ToCanonicalQuestion(question, images))
            .ToList();
    }

    public static List<StudentQuestion> ForDelivery(
        IReadOnlyList<StudentQuestion> canonical,
        QuizAggregate quiz)
    {
        ArgumentNullException.ThrowIfNull(canonical);
        ArgumentNullException.ThrowIfNull(quiz);

        var types = quiz.Questions.OrderBy(question => question.Order).Select(question => question.Type).ToList();
        if (types.Count != canonical.Count)
        {
            throw new InvalidOperationException("Canonical student questions do not match the quiz.");
        }

        var delivered = new List<StudentQuestion>(canonical.Count);
        for (var index = 0; index < canonical.Count; index++)
        {
            delivered.Add(ForDelivery(canonical[index], types[index]));
        }

        return delivered;
    }

    private static StudentQuestion ToCanonicalQuestion(
        Question question,
        IReadOnlyDictionary<string, QuizImageMetadata>? images)
    {
        var orderedChoices = question.Choices.OrderBy(choice => choice.Order).ToList();
        var choices = orderedChoices
            .Select(choice => new StudentChoice(
                choice.Id.ToString(),
                ChoiceText(question.Type, choice)))
            .ToList();

        return new StudentQuestion(
            question.Id.ToString(),
            question.Prompt,
            ToStudentType(question.Type),
            choices,
            Terms(question.Type, orderedChoices),
            ToStudentImage(question.ImageId, images),
            question.Points,
            ToOpenTextInput(question));
    }

    private static string? ToOpenTextInput(Question question)
    {
        return question.Type == QuestionType.OpenText ? OpenTextInputKind(question.OpenTextRule) : null;
    }

    internal static string? OpenTextInputKind(OpenTextRule? rule)
    {
        return rule?.Mode switch
        {
            OpenTextMode.Numeric => "numeric",
            OpenTextMode.ProgramOutput => "multiline",
            _ => null
        };
    }

    private static StudentImage? ToStudentImage(
        string? imageId,
        IReadOnlyDictionary<string, QuizImageMetadata>? images)
    {
        if (string.IsNullOrWhiteSpace(imageId) || images is null)
        {
            return null;
        }

        if (!images.TryGetValue(imageId, out var meta))
        {
            return null;
        }

        return new StudentImage($"images/{imageId}", meta.Width, meta.Height);
    }

    private static StudentQuestion ForDelivery(StudentQuestion question, QuestionType type)
    {
        if (!ShufflesChoices(type))
        {
            return question;
        }

        var choices = question.Choices.ToList();
        var storedOrder = choices.Select(choice => choice.Id).ToList();
        Shuffle(choices);
        if (choices.Select(choice => choice.Id).SequenceEqual(storedOrder))
        {
            (choices[0], choices[1]) = (choices[1], choices[0]);
        }

        return question with { Choices = choices };
    }

    internal static string ToStudentType(QuestionType type)
    {
        return type switch
        {
            QuestionType.SingleChoice => QuizTakingService.SingleChoiceType,
            QuestionType.MultipleChoice => QuizTakingService.MultipleChoiceType,
            QuestionType.OpenText => QuizTakingService.OpenTextType,
            QuestionType.Order => QuizTakingService.OrderType,
            QuestionType.Matching => QuizTakingService.MatchingType
        };
    }

    private static string ChoiceText(QuestionType type, Choice choice)
    {
        return type switch
        {
            QuestionType.Matching => choice.Match,
            QuestionType.SingleChoice or QuestionType.MultipleChoice or QuestionType.OpenText or QuestionType.Order
                => choice.Text
        };
    }

    private static List<string> Terms(QuestionType type, IReadOnlyList<Choice> orderedChoices)
    {
        return type switch
        {
            QuestionType.Matching => orderedChoices.Select(choice => choice.Text).ToList(),
            QuestionType.SingleChoice or QuestionType.MultipleChoice or QuestionType.OpenText or QuestionType.Order
                => []
        };
    }

    private static bool ShufflesChoices(QuestionType type)
    {
        return type switch
        {
            QuestionType.Order or QuestionType.Matching => true,
            QuestionType.SingleChoice or QuestionType.MultipleChoice or QuestionType.OpenText => false
        };
    }

    private static void Shuffle(List<StudentChoice> choices)
    {
        for (var index = choices.Count - 1; index > 0; index--)
        {
            var swapIndex = Random.Shared.Next(index + 1);
            (choices[index], choices[swapIndex]) = (choices[swapIndex], choices[index]);
        }
    }
}
