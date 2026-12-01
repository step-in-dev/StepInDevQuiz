using System.Text.Json;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;
using QuizImage = StepInDev.Quiz.Domain.Quizzes.QuizImage;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizAnalyticsService : IQuizAnalyticsService
{
    public const int MaxOpenTextWrongAnswers = 8;
    public const int MaxOrderWrongSequences = 5;
    public const int MaxMatchingWrongMatches = 5;
    public const string OtherWrongAnswersLabel = "Другие ответы";

    private readonly IQuizRepository _quizzes;
    private readonly IQuizAttemptRepository _attempts;
    private readonly IQuizImageRepository _images;

    public QuizAnalyticsService(
        IQuizRepository quizzes,
        IQuizAttemptRepository attempts,
        IQuizImageRepository images)
    {
        _quizzes = quizzes;
        _attempts = attempts;
        _images = images;
    }

    public async Task<QuizAnalyticsReport> GetReport(
        Guid quizId,
        CancellationToken cancellationToken = default)
    {
        if (quizId == Guid.Empty)
        {
            throw new ArgumentException("Нужен идентификатор теста.", nameof(quizId));
        }

        var quiz = await _quizzes.GetById(quizId, cancellationToken);
        var rows = await _attempts.ListSubmittedDetailsByQuizId(quizId, cancellationToken);
        var parsed = ParseRows(rows);
        if (quiz is null && parsed.Count == 0)
        {
            throw new QuizNotFoundException(quizId);
        }

        var title = ResolveTitle(quiz, parsed);
        DateTimeOffset? latestSubmittedAt = parsed.Count == 0
            ? null
            : parsed.Max(item => item.SubmittedAt);

        var buckets = BuildBuckets(quiz, parsed);
        var imageIds = buckets.Values
            .Select(bucket => bucket.ResolvedImageId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Cast<string>()
            .Distinct(StringComparer.Ordinal);
        var images = await _images.GetMetadata(imageIds, cancellationToken);
        var questions = OrderBuckets(quiz, buckets)
            .Select((bucket, index) => ToQuestionAnalytics(bucket, index + 1, images))
            .ToList();

        return new QuizAnalyticsReport(
            quizId,
            title,
            parsed.Count,
            latestSubmittedAt,
            questions);
    }

    public async Task<QuizImageData> GetImage(
        Guid quizId,
        string imageId,
        CancellationToken cancellationToken = default)
    {
        if (quizId == Guid.Empty)
        {
            throw new ArgumentException("Нужен идентификатор теста.", nameof(quizId));
        }

        if (string.IsNullOrWhiteSpace(imageId) || !QuizImage.IsValidId(imageId))
        {
            throw new QuizNotFoundException(quizId);
        }

        var quiz = await _quizzes.GetById(quizId, cancellationToken);
        if (quiz?.Questions.Any(question => question.ImageId == imageId) != true)
        {
            var rows = await _attempts.ListSubmittedDetailsByQuizId(quizId, cancellationToken);
            if (!SnapshotReferencesImage(rows, imageId))
            {
                throw new QuizNotFoundException(quizId);
            }
        }

        var image = await _images.GetById(imageId, cancellationToken)
            ?? throw new QuizNotFoundException(quizId);

        return new QuizImageData(image.Id, image.ContentType, image.Width, image.Height, image.Data);
    }

    private static List<ParsedAttempt> ParseRows(IReadOnlyList<QuizAttemptSnapshotRow> rows)
    {
        var parsed = new List<ParsedAttempt>(rows.Count);
        foreach (var row in rows)
        {
            if (TryParse(row, out var attempt))
            {
                parsed.Add(attempt);
            }
        }

        return parsed;
    }

    private static bool TryParse(QuizAttemptSnapshotRow row, out ParsedAttempt attempt)
    {
        attempt = default!;
        if (string.IsNullOrWhiteSpace(row.AnswersJson)
            || string.IsNullOrWhiteSpace(row.QuizSnapshotJson)
            || string.IsNullOrWhiteSpace(row.GradeJson))
        {
            return false;
        }

        try
        {
            var snapshot = JsonSerializer.Deserialize(
                row.QuizSnapshotJson,
                QuizSnapshotJsonContext.Default.QuizSnapshot);
            var submission = JsonSerializer.Deserialize(
                row.AnswersJson,
                QuizSnapshotJsonContext.Default.QuizSubmission);
            var grade = JsonSerializer.Deserialize(
                row.GradeJson,
                QuizSnapshotJsonContext.Default.QuizGrade);
            if (snapshot is null
                || submission is null
                || grade is null
                || !HasValidPayload(snapshot, submission, grade))
            {
                return false;
            }

            attempt = new ParsedAttempt(
                row.SubmittedAt,
                snapshot.WithNormalizedQuestionPoints(),
                submission,
                grade);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool HasValidPayload(
        QuizSnapshot snapshot,
        QuizSubmission submission,
        QuizGrade grade)
    {
        if (snapshot.Questions is null
            || submission.Answers is null
            || grade.Questions is null)
        {
            return false;
        }

        if (snapshot.Questions.Any(question =>
                question is null
                || question.Choices is null
                || question.Choices.Any(choice => choice is null)))
        {
            return false;
        }

        return submission.Answers.All(answer => answer is not null)
            && grade.Questions.All(item => item is not null);
    }

    private static string ResolveTitle(QuizAggregate? quiz, IReadOnlyList<ParsedAttempt> parsed)
    {
        if (quiz is not null)
        {
            return string.IsNullOrWhiteSpace(quiz.Title)
                ? QuizTakingService.UntitledTitle
                : quiz.Title;
        }

        var latest = parsed.MaxBy(item => item.SubmittedAt);
        var title = latest?.Snapshot.Title;
        return string.IsNullOrWhiteSpace(title)
            ? QuizTakingService.UntitledTitle
            : title;
    }

    private static Dictionary<Guid, QuestionBucket> BuildBuckets(
        QuizAggregate? quiz,
        IReadOnlyList<ParsedAttempt> parsed)
    {
        var buckets = new Dictionary<Guid, QuestionBucket>();
        if (quiz is not null)
        {
            foreach (var question in quiz.Questions)
            {
                buckets[question.Id] = QuestionBucket.FromCurrent(question);
            }
        }

        var includeUnknownQuestions = quiz is null;
        foreach (var attempt in parsed.OrderBy(item => item.SubmittedAt))
        {
            ApplyAttempt(buckets, attempt, includeUnknownQuestions);
        }

        return buckets;
    }

    private static void ApplyAttempt(
        Dictionary<Guid, QuestionBucket> buckets,
        ParsedAttempt attempt,
        bool includeUnknownQuestions)
    {
        var answersByQuestion = QuizAnalyticsAccumulator.LastWins(
            attempt.Submission.Answers,
            answer => answer.QuestionId);
        var gradesByQuestion = QuizAnalyticsAccumulator.LastWins(
            attempt.Grade.Questions,
            item => item.QuestionId);
        foreach (var snapshotQuestion in attempt.Snapshot.Questions)
        {
            if (!buckets.TryGetValue(snapshotQuestion.Id, out var bucket))
            {
                if (!includeUnknownQuestions)
                {
                    continue;
                }

                bucket = QuestionBucket.FromSnapshot(snapshotQuestion, attempt.SubmittedAt);
                buckets[snapshotQuestion.Id] = bucket;
            }
            else
            {
                bucket.NoteSnapshot(snapshotQuestion, attempt.SubmittedAt);
            }

            answersByQuestion.TryGetValue(snapshotQuestion.Id, out var answer);
            gradesByQuestion.TryGetValue(snapshotQuestion.Id, out var questionGrade);
            bucket.AddAttempt(snapshotQuestion, answer, questionGrade);
        }
    }

    private static IEnumerable<QuestionBucket> OrderBuckets(
        QuizAggregate? quiz,
        Dictionary<Guid, QuestionBucket> buckets)
    {
        if (quiz is not null)
        {
            foreach (var question in quiz.Questions.OrderBy(item => item.Order))
            {
                if (buckets.TryGetValue(question.Id, out var current))
                {
                    yield return current;
                }
            }

            yield break;
        }

        foreach (var bucket in buckets.Values
                     .OrderBy(item => item.LatestSnapshotAt)
                     .ThenBy(item => item.Id))
        {
            yield return bucket;
        }
    }

    private static QuestionAnalytics ToQuestionAnalytics(
        QuestionBucket bucket,
        int number,
        IReadOnlyDictionary<string, QuizImageMetadata> images)
    {
        var definition = bucket.Definition;
        QuestionAnalyticsImage? image = null;
        if (!string.IsNullOrWhiteSpace(bucket.ResolvedImageId)
            && images.TryGetValue(bucket.ResolvedImageId, out var meta))
        {
            image = new QuestionAnalyticsImage(meta.Id, meta.Width, meta.Height);
        }

        return new QuestionAnalytics(
            bucket.Id,
            number,
            definition.Prompt,
            StudentContent.ToStudentType(bucket.AnalyticsType),
            bucket.IsDeleted,
            bucket.SeenCount,
            bucket.AnsweredCount,
            bucket.CorrectCount,
            bucket.WrongCount,
            bucket.SkippedCount,
            Percent(bucket.CorrectCount, bucket.SeenCount),
            image,
            BuildChoices(bucket),
            BuildOpenText(bucket),
            BuildMatching(bucket),
            BuildOrder(bucket));
    }

    private static List<ChoiceFrequency>? BuildChoices(QuestionBucket bucket)
    {
        if (bucket.AnalyticsType is not (QuestionType.SingleChoice or QuestionType.MultipleChoice))
        {
            return null;
        }

        var result = new List<ChoiceFrequency>();
        var seen = new HashSet<Guid>();
        var displayById = QuizAnalyticsAccumulator.LastWins(bucket.Definition.Choices, choice => choice.Id);
        var gradedById = QuizAnalyticsAccumulator.LastWins(bucket.CorrectnessSource.Choices, choice => choice.Id);
        foreach (var choice in bucket.AnalyticsShape.Choices)
        {
            if (!seen.Add(choice.Id))
            {
                continue;
            }
            var count = bucket.ChoiceCounts.GetValueOrDefault(choice.Id);
            var text = displayById.TryGetValue(choice.Id, out var display) ? display.Text : choice.Text;
            var isCorrect = gradedById.TryGetValue(choice.Id, out var graded)
                ? graded.IsCorrect
                : choice.IsCorrect;
            result.Add(new ChoiceFrequency(
                choice.Id,
                text,
                isCorrect,
                count,
                Percent(count, bucket.SeenCount)));
        }

        foreach (var (choiceId, count) in bucket.ChoiceCounts
                     .Where(pair => !seen.Contains(pair.Key))
                     .OrderByDescending(pair => pair.Value))
        {
            var text = bucket.OrphanChoiceText.GetValueOrDefault(choiceId, choiceId.ToString());
            result.Add(new ChoiceFrequency(
                choiceId,
                text,
                IsCorrect: false,
                count,
                Percent(count, bucket.SeenCount)));
        }

        return result;
    }

    private static OpenTextAnalytics? BuildOpenText(QuestionBucket bucket)
    {
        if (bucket.AnalyticsType != QuestionType.OpenText)
        {
            return null;
        }

        var ranked = bucket.WrongTexts.Values
            .OrderByDescending(group => group.Total)
            .ThenBy(group => group.BestText, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var top = ranked
            .Take(MaxOpenTextWrongAnswers)
            .Select(group => new WrongTextFrequency(group.BestText, group.Total))
            .ToList();
        var other = ranked.Skip(MaxOpenTextWrongAnswers).Sum(group => group.Total);
        return new OpenTextAnalytics(bucket.CorrectnessSource.AcceptedAnswer, top, other);
    }

    private static MatchingAnalytics? BuildMatching(QuestionBucket bucket)
    {
        if (bucket.AnalyticsType != QuestionType.Matching)
        {
            return null;
        }

        var shape = bucket.AnalyticsShape;
        var displayById = QuizAnalyticsAccumulator.LastWins(bucket.Definition.Choices, choice => choice.Id);
        var gradedById = QuizAnalyticsAccumulator.LastWins(bucket.CorrectnessSource.Choices, choice => choice.Id);
        var terms = new List<MatchingTermAnalytics>(shape.Choices.Count);
        var seen = new HashSet<Guid>();
        foreach (var choice in shape.Choices)
        {
            if (!seen.Add(choice.Id))
            {
                continue;
            }

            if (!bucket.MatchingTerms.TryGetValue(choice.Id, out var term))
            {
                term = new MatchingTermStats();
            }

            var wrong = term.WrongMatches.Values
                .OrderByDescending(group => group.Total)
                .ThenBy(group => group.BestText, StringComparer.CurrentCultureIgnoreCase)
                .Take(MaxMatchingWrongMatches)
                .Select(group => new WrongTextFrequency(group.BestText, group.Total))
                .ToList();
            var termText = displayById.TryGetValue(choice.Id, out var overlay) ? overlay.Text : choice.Text;
            var expected = gradedById.TryGetValue(choice.Id, out var expectedChoice)
                ? expectedChoice.Match
                : choice.Match;
            terms.Add(new MatchingTermAnalytics(
                termText,
                expected,
                term.CorrectCount,
                term.WrongCount,
                wrong));
        }

        return new MatchingAnalytics(terms);
    }

    private static OrderAnalytics? BuildOrder(QuestionBucket bucket)
    {
        if (bucket.AnalyticsType != QuestionType.Order)
        {
            return null;
        }

        var displayById = QuizAnalyticsAccumulator.LastWins(bucket.Definition.Choices, choice => choice.Id);
        var correct = bucket.CorrectnessSource.Choices
            .Select(choice => displayById.TryGetValue(choice.Id, out var overlay) ? overlay.Text : choice.Text)
            .ToList();
        var wrong = bucket.WrongSequences.Values
            .OrderByDescending(group => group.Count)
            .ThenBy(group => string.Join('\u001f', group.Sequence), StringComparer.CurrentCultureIgnoreCase)
            .Take(MaxOrderWrongSequences)
            .Select(group => new WrongSequenceFrequency(group.Sequence, group.Count))
            .ToList();
        return new OrderAnalytics(correct, wrong);
    }

    private static int Percent(int count, int total) =>
        total <= 0 ? 0 : (int)Math.Round(100.0 * count / total, MidpointRounding.AwayFromZero);

    private static bool SnapshotReferencesImage(
        IReadOnlyList<QuizAttemptSnapshotRow> rows,
        string imageId)
    {
        foreach (var snapshotJson in rows.Select(row => row.QuizSnapshotJson))
        {
            if (snapshotJson?.Contains(imageId, StringComparison.Ordinal) != true)
            {
                continue;
            }

            try
            {
                var snapshot = JsonSerializer.Deserialize(
                    snapshotJson,
                    QuizSnapshotJsonContext.Default.QuizSnapshot);
                if (snapshot?.Questions is not null
                    && snapshot.Questions.Any(question => question?.ImageId == imageId))
                {
                    return true;
                }
            }
            catch (JsonException)
            {
                // Malformed snapshot JSON — skip the row.
            }
        }

        return false;
    }

    private sealed record ParsedAttempt(
        DateTimeOffset SubmittedAt,
        QuizSnapshot Snapshot,
        QuizSubmission Submission,
        QuizGrade Grade);
}
