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
                    QuizSnapshotJsonContext.Default.QuizSnapshot)
                ?.WithNormalizedQuestionPoints();
            var submission = JsonSerializer.Deserialize(
                row.AnswersJson,
                QuizSnapshotJsonContext.Default.QuizSubmission);
            var grade = JsonSerializer.Deserialize(
                row.GradeJson,
                QuizSnapshotJsonContext.Default.QuizGrade);
            if (snapshot is null || submission is null || grade is null)
            {
                return false;
            }

            attempt = new ParsedAttempt(row.SubmittedAt, snapshot, submission, grade);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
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

        foreach (var attempt in parsed.OrderBy(item => item.SubmittedAt))
        {
            try
            {
                ApplyAttempt(buckets, attempt);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                // Malformed attempt payload that LastWins cannot absorb — skip the row.
            }
        }

        return buckets;
    }

    private static void ApplyAttempt(
        Dictionary<Guid, QuestionBucket> buckets,
        ParsedAttempt attempt)
    {
        var answersByQuestion = LastWins(attempt.Submission.Answers, answer => answer.QuestionId);
        var gradesByQuestion = LastWins(attempt.Grade.Questions, item => item.QuestionId);
        foreach (var snapshotQuestion in attempt.Snapshot.Questions)
        {
            if (!buckets.TryGetValue(snapshotQuestion.Id, out var bucket))
            {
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

    private static Dictionary<Guid, T> LastWins<T>(IEnumerable<T> items, Func<T, Guid> key)
    {
        var map = new Dictionary<Guid, T>();
        foreach (var item in items)
        {
            map[key(item)] = item;
        }

        return map;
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
        }

        foreach (var bucket in buckets.Values
                     .Where(item => item.IsDeleted)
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
        var displayById = LastWins(bucket.Definition.Choices, choice => choice.Id);
        var gradedById = LastWins(bucket.CorrectnessSource.Choices, choice => choice.Id);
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
        var displayById = LastWins(bucket.Definition.Choices, choice => choice.Id);
        var gradedById = LastWins(bucket.CorrectnessSource.Choices, choice => choice.Id);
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
                var text = displayById.TryGetValue(choice.Id, out var display) ? display.Text : choice.Text;
                var match = gradedById.TryGetValue(choice.Id, out var graded) ? graded.Match : choice.Match;
                term = new MatchingTermStats(text, match);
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

        var displayById = LastWins(bucket.Definition.Choices, choice => choice.Id);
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
        foreach (var row in rows)
        {
            if (!TryParse(row, out var attempt))
            {
                continue;
            }

            if (attempt.Snapshot.Questions.Any(question => question.ImageId == imageId))
            {
                return true;
            }
        }

        return false;
    }

    private sealed record ParsedAttempt(
        DateTimeOffset SubmittedAt,
        QuizSnapshot Snapshot,
        QuizSubmission Submission,
        QuizGrade Grade);

    private sealed class QuestionBucket
    {
        private QuestionBucket(Guid id, QuizSnapshotQuestion definition, bool isDeleted)
        {
            Id = id;
            Definition = definition;
            IsDeleted = isDeleted;
            CurrentImageId = isDeleted ? null : definition.ImageId;
        }

        public Guid Id { get; }

        public QuizSnapshotQuestion Definition { get; private set; }

        public QuizSnapshotQuestion? LatestSnapshot { get; private set; }

        public QuestionType AnalyticsType => LatestSnapshot?.Type ?? Definition.Type;

        public QuizSnapshotQuestion AnalyticsShape =>
            LatestSnapshot is { } snapshot && snapshot.Type != Definition.Type
                ? snapshot
                : Definition;

        public QuizSnapshotQuestion CorrectnessSource => LatestSnapshot ?? Definition;

        public bool IsDeleted { get; }

        public DateTimeOffset LatestSnapshotAt { get; private set; }

        public string? CurrentImageId { get; }

        public string? SnapshotImageId { get; private set; }

        public string? ResolvedImageId =>
            !string.IsNullOrWhiteSpace(CurrentImageId) ? CurrentImageId : SnapshotImageId;

        public int SeenCount { get; private set; }

        public int CorrectCount { get; private set; }

        public int WrongCount { get; private set; }

        public int SkippedCount { get; private set; }

        public int AnsweredCount => CorrectCount + WrongCount;

        public Dictionary<Guid, int> ChoiceCounts { get; } = [];

        public Dictionary<Guid, string> OrphanChoiceText { get; } = [];

        public Dictionary<string, TextGroup> WrongTexts { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<Guid, MatchingTermStats> MatchingTerms { get; } = [];

        public Dictionary<string, SequenceGroup> WrongSequences { get; } = new(StringComparer.Ordinal);

        public static QuestionBucket FromCurrent(Question question)
        {
            var definition = new QuizSnapshotQuestion(
                question.Id,
                question.Prompt,
                question.Type,
                question.AcceptedAnswer,
                question.Choices
                    .OrderBy(choice => choice.Order)
                    .Select(choice => new QuizSnapshotChoice(
                        choice.Id,
                        choice.Text,
                        choice.IsCorrect,
                        choice.Match))
                    .ToList(),
                question.Points,
                question.ImageId);
            return new QuestionBucket(question.Id, definition, isDeleted: false);
        }

        public static QuestionBucket FromSnapshot(QuizSnapshotQuestion question, DateTimeOffset submittedAt)
        {
            var bucket = new QuestionBucket(question.Id, question, isDeleted: true)
            {
                LatestSnapshotAt = submittedAt,
                LatestSnapshot = question,
                SnapshotImageId = question.ImageId
            };
            return bucket;
        }

        public void NoteSnapshot(QuizSnapshotQuestion question, DateTimeOffset submittedAt)
        {
            if (submittedAt >= LatestSnapshotAt)
            {
                LatestSnapshotAt = submittedAt;
                LatestSnapshot = question;
                SnapshotImageId = question.ImageId;
                if (IsDeleted)
                {
                    Definition = question;
                }
            }
        }

        public void AddAttempt(
            QuizSnapshotQuestion snapshotQuestion,
            SubmittedAnswer? answer,
            QuestionGrade? questionGrade)
        {
            SeenCount++;
            var isCorrect = questionGrade?.IsCorrect == true;
            var hasAnswer = SubmittedAnswerRules.HasReceivedAnswer(snapshotQuestion, answer);
            if (isCorrect)
            {
                CorrectCount++;
            }
            else if (hasAnswer)
            {
                WrongCount++;
            }
            else
            {
                SkippedCount++;
            }

            switch (snapshotQuestion.Type)
            {
                case QuestionType.SingleChoice:
                    AddSingleChoice(snapshotQuestion, answer);
                    break;
                case QuestionType.MultipleChoice:
                    AddMultipleChoice(snapshotQuestion, answer);
                    break;
                case QuestionType.OpenText:
                    if (!isCorrect && hasAnswer)
                    {
                        AddWrongText(WrongTexts, answer!.Text);
                    }

                    break;
                case QuestionType.Matching:
                    AddMatching(snapshotQuestion, answer, hasAnswer);
                    break;
                case QuestionType.Order:
                    if (!isCorrect && hasAnswer)
                    {
                        AddWrongSequence(snapshotQuestion, answer!);
                    }

                    break;
            }
        }

        private void AddSingleChoice(QuizSnapshotQuestion snapshotQuestion, SubmittedAnswer? answer)
        {
            if (answer?.ChoiceIds is not { Count: 1 })
            {
                return;
            }

            var selected = answer.ChoiceIds[0];
            if (selected == Guid.Empty)
            {
                return;
            }

            ChoiceCounts[selected] = ChoiceCounts.GetValueOrDefault(selected) + 1;
            RememberChoiceText(snapshotQuestion, selected);
        }

        private void AddMultipleChoice(QuizSnapshotQuestion snapshotQuestion, SubmittedAnswer? answer)
        {
            foreach (var selected in answer?.ChoiceIds ?? [])
            {
                if (selected == Guid.Empty)
                {
                    continue;
                }

                ChoiceCounts[selected] = ChoiceCounts.GetValueOrDefault(selected) + 1;
                RememberChoiceText(snapshotQuestion, selected);
            }
        }

        private void AddMatching(
            QuizSnapshotQuestion snapshotQuestion,
            SubmittedAnswer? answer,
            bool hasAnswer)
        {
            if (!hasAnswer)
            {
                return;
            }

            var submitted = answer?.ChoiceIds ?? [];
            var byId = LastWins(snapshotQuestion.Choices, choice => choice.Id);
            for (var index = 0; index < snapshotQuestion.Choices.Count; index++)
            {
                var termChoice = snapshotQuestion.Choices[index];
                if (!MatchingTerms.TryGetValue(termChoice.Id, out var term))
                {
                    var canonical = Definition.Choices.FirstOrDefault(choice => choice.Id == termChoice.Id);
                    term = new MatchingTermStats(
                        canonical?.Text ?? termChoice.Text,
                        canonical?.Match ?? termChoice.Match);
                    MatchingTerms[termChoice.Id] = term;
                }

                if (index >= submitted.Count)
                {
                    continue;
                }

                var submittedId = submitted[index];
                if (submittedId == Guid.Empty)
                {
                    continue;
                }

                if (submittedId == termChoice.Id)
                {
                    term.CorrectCount++;
                    continue;
                }

                term.WrongCount++;
                var matchText = byId.TryGetValue(submittedId, out var meaning)
                    && !string.IsNullOrWhiteSpace(meaning.Match)
                    ? meaning.Match
                    : submittedId.ToString();
                AddWrongText(term.WrongMatches, matchText);
            }
        }

        private void AddWrongSequence(QuizSnapshotQuestion snapshotQuestion, SubmittedAnswer answer)
        {
            var byId = LastWins(snapshotQuestion.Choices, choice => choice.Id);
            var texts = new List<string>();
            var keyParts = new List<string>();
            foreach (var choiceId in answer.ChoiceIds ?? [])
            {
                keyParts.Add(choiceId.ToString());
                if (byId.TryGetValue(choiceId, out var choice))
                {
                    texts.Add(choice.Text);
                }
                else
                {
                    var canonical = Definition.Choices.FirstOrDefault(item => item.Id == choiceId);
                    texts.Add(canonical?.Text ?? choiceId.ToString());
                }
            }

            var key = string.Join('\u001f', keyParts);
            if (WrongSequences.TryGetValue(key, out var group))
            {
                group.Count++;
                return;
            }

            WrongSequences[key] = new SequenceGroup(texts, 1);
        }

        private void RememberChoiceText(QuizSnapshotQuestion snapshotQuestion, Guid choiceId)
        {
            if (Definition.Choices.Any(choice => choice.Id == choiceId)
                || OrphanChoiceText.ContainsKey(choiceId))
            {
                return;
            }

            var snapshotChoice = snapshotQuestion.Choices.FirstOrDefault(choice => choice.Id == choiceId);
            if (snapshotChoice is not null)
            {
                OrphanChoiceText[choiceId] = snapshotChoice.Text;
            }
        }

        private static void AddWrongText(Dictionary<string, TextGroup> groups, string? text)
        {
            var trimmed = text?.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                return;
            }

            if (!groups.TryGetValue(trimmed, out var group))
            {
                groups[trimmed] = new TextGroup(trimmed);
                return;
            }

            group.Add(trimmed);
        }
    }

    private sealed class TextGroup
    {
        private readonly Dictionary<string, int> _casings = new(StringComparer.Ordinal);

        public TextGroup(string original)
        {
            BestText = original;
            _casings[original] = 1;
            Total = 1;
        }

        public string BestText { get; private set; }

        public int Total { get; private set; }

        public void Add(string original)
        {
            Total++;
            var count = _casings.GetValueOrDefault(original) + 1;
            _casings[original] = count;
            if (count > _casings.GetValueOrDefault(BestText))
            {
                BestText = original;
            }
        }
    }

    private sealed class MatchingTermStats
    {
        public MatchingTermStats(string term, string expectedMatch)
        {
            Term = term;
            ExpectedMatch = expectedMatch;
        }

        public string Term { get; }

        public string ExpectedMatch { get; }

        public int CorrectCount { get; set; }

        public int WrongCount { get; set; }

        public Dictionary<string, TextGroup> WrongMatches { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class SequenceGroup
    {
        public SequenceGroup(IReadOnlyList<string> sequence, int count)
        {
            Sequence = sequence;
            Count = count;
        }

        public IReadOnlyList<string> Sequence { get; }

        public int Count { get; set; }
    }
}
