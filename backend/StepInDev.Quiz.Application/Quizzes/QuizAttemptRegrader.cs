using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

internal static class QuizAttemptRegrader
{
    public static QuizGrade ApplyManualOverride(
        QuizGrade current,
        QuizSnapshot snapshot,
        Guid questionId,
        int? earnedPoints)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(snapshot);

        var questions = current.Questions.ToList();
        var index = questions.FindLastIndex(item => item.QuestionId == questionId);
        if (index < 0)
        {
            throw new QuizAttemptInvalidException("Вопрос не найден в попытке.");
        }

        var existing = questions[index];
        var snapshotQuestion = snapshot.Questions.LastOrDefault(item => item.Id == questionId);
        var totalPoints = existing.TotalPoints is int stored && stored > 0
            ? stored
            : snapshotQuestion?.Points ?? QuizLimits.DefaultQuestionPoints;

        QuestionGrade updated;
        if (earnedPoints is int pts)
        {
            if (pts < 0 || pts > totalPoints)
            {
                throw new QuizAttemptInvalidException($"Баллы должны быть от 0 до {totalPoints}.");
            }

            var auto = existing.AutoEarnedPoints
                ?? existing.EarnedPoints
                ?? (existing.IsCorrect ? totalPoints : 0);
            updated = existing with
            {
                AutoEarnedPoints = auto,
                EarnedPoints = pts,
                IsCorrect = pts == totalPoints,
                IsManualOverride = true,
                TotalPoints = totalPoints
            };
        }
        else
        {
            var auto = existing.AutoEarnedPoints
                ?? existing.EarnedPoints
                ?? (existing.IsCorrect ? totalPoints : 0);
            updated = existing with
            {
                EarnedPoints = auto,
                IsCorrect = auto == totalPoints,
                IsManualOverride = null,
                AutoEarnedPoints = null,
                TotalPoints = totalPoints
            };
        }

        questions[index] = updated;
        return Rebuild(questions, snapshot);
    }

    public static QuizGrade? RegradeOpenTextQuestion(
        QuizGrade current,
        QuizSubmission submission,
        QuizSnapshot snapshot,
        Question updatedQuestion)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(submission);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(updatedQuestion);

        var questions = current.Questions.ToList();
        var index = questions.FindLastIndex(item => item.QuestionId == updatedQuestion.Id);
        if (index < 0)
        {
            return null;
        }

        var existing = questions[index];
        var snapshotQuestion = snapshot.Questions.LastOrDefault(item => item.Id == updatedQuestion.Id);
        var totalPoints = existing.TotalPoints is int stored && stored > 0
            ? stored
            : snapshotQuestion?.Points ?? updatedQuestion.Points;
        var answer = submission.Answers.LastOrDefault(item => item.QuestionId == updatedQuestion.Id);
        var matches = OpenTextMatcher.IsMatch(answer?.Text, updatedQuestion.AcceptedAnswer, updatedQuestion.OpenTextRule);
        var autoEarned = matches ? totalPoints : 0;

        QuestionGrade updated;
        if (existing.IsManualOverride == true)
        {
            if (matches && existing.EarnedPoints == totalPoints)
            {
                updated = existing with
                {
                    EarnedPoints = totalPoints,
                    IsCorrect = true,
                    IsManualOverride = null,
                    AutoEarnedPoints = null,
                    TotalPoints = totalPoints
                };
            }
            else
            {
                return null;
            }
        }
        else
        {
            updated = existing with
            {
                EarnedPoints = autoEarned,
                IsCorrect = matches,
                IsManualOverride = null,
                AutoEarnedPoints = null,
                TotalPoints = totalPoints
            };
        }

        if (GradeEquals(existing, updated))
        {
            return null;
        }

        questions[index] = updated;
        return Rebuild(questions, snapshot);
    }

    private static bool GradeEquals(QuestionGrade left, QuestionGrade right) =>
        left.IsCorrect == right.IsCorrect
        && left.EarnedPoints == right.EarnedPoints
        && left.TotalPoints == right.TotalPoints
        && left.IsManualOverride == right.IsManualOverride
        && left.AutoEarnedPoints == right.AutoEarnedPoints;

    private static QuizGrade Rebuild(IReadOnlyList<QuestionGrade> questions, QuizSnapshot snapshot)
    {
        var snapshotPoints = new Dictionary<Guid, int>();
        foreach (var question in snapshot.Questions)
        {
            snapshotPoints[question.Id] = question.Points;
        }

        var earned = 0;
        var total = 0;
        foreach (var item in questions)
        {
            var itemTotal = item.TotalPoints is int stored && stored > 0
                ? stored
                : snapshotPoints.GetValueOrDefault(item.QuestionId, QuizLimits.DefaultQuestionPoints);
            earned += item.EarnedPoints ?? (item.IsCorrect ? itemTotal : 0);
            total += itemTotal;
        }

        return new QuizGrade(earned, total, questions);
    }
}
