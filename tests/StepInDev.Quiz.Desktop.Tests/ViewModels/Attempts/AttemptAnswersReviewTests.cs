using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class AttemptAnswersReviewTests
{
    [Test]
    public void AttemptAnswersReview_IncludesFullPromptAndMatchingPairs()
    {
        var questionId = Guid.NewGuid();
        var leftId = Guid.NewGuid();
        var rightId = Guid.NewGuid();
        var prompt =
            "Соотнесите понятия: Робот, поле, обстановка и клетка с рисунком домика. "
            + "Ответ должен включать все четыре пары полностью, без сокращений, "
            + "и ещё пояснение, зачем нужен каждый термин в учебной формулировке.";
        Assert.That(prompt.Length, Is.GreaterThan(120));

        var answerLeft =
            "Робот → синий квадрат, который перемещается по полю из клеток";
        var answerRight =
            "клетка с рисунком домика → место, куда приходит Робот в конце выполнения программы";

        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    prompt,
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new QuizSnapshotChoice(leftId, "Робот", false, "синий квадрат, который перемещается по полю из клеток"),
                        new QuizSnapshotChoice(rightId, "клетка с рисунком домика", false, "место, куда приходит Робот в конце выполнения программы")
                    ])
            ]);
        var submission = new QuizSubmission(
            [new SubmittedAnswer(questionId, [leftId, rightId], null)]);
        var grade = new QuizGrade(1, 1, [new QuestionGrade(questionId, true)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items, Has.Count.EqualTo(1));
        Assert.That(items[0].Prompt, Is.EqualTo(prompt));
        Assert.That(items[0].HeaderText, Does.Contain(prompt));
        Assert.That(items[0].HeaderText, Does.Not.Contain("…"));
        Assert.That(items[0].Verdict, Is.EqualTo("верно"));
        Assert.That(items[0].IsCorrect, Is.True);
        Assert.That(items[0].IsIncorrect, Is.False);
        Assert.That(items[0].HasVerdict, Is.True);
        Assert.That(items[0].AnswerText, Does.Contain(answerLeft));
        Assert.That(items[0].AnswerText, Does.Contain(answerRight));
    }

    [Test]
    public void AttemptAnswersReview_WrongAnswerShowsIncorrect()
    {
        var questionId = Guid.NewGuid();
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Capital?",
                    QuestionType.OpenText,
                    "Paris",
                    [])
            ]);
        var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, "Lyon")]);
        var grade = new QuizGrade(0, 1, [new QuestionGrade(questionId, false)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items[0].Verdict, Is.EqualTo("неверно"));
        Assert.That(items[0].IsIncorrect, Is.True);
        Assert.That(items[0].IsCorrect, Is.False);
        Assert.That(items[0].HasVerdict, Is.True);
        Assert.That(items[0].AnswerText, Is.EqualTo("Lyon"));
        Assert.That(items[0].HeaderText, Does.Contain("неверно"));
    }

    [Test]
    public void AttemptAnswersReview_MissingAnswerHidesVerdict()
    {
        var answeredId = Guid.NewGuid();
        var missingId = Guid.NewGuid();
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    answeredId,
                    "Capital?",
                    QuestionType.OpenText,
                    "Paris",
                    []),
                new QuizSnapshotQuestion(
                    missingId,
                    "River?",
                    QuestionType.OpenText,
                    "Seine",
                    [])
            ]);
        var submission = new QuizSubmission([new SubmittedAnswer(answeredId, null, "Paris")]);
        var grade = new QuizGrade(
            1,
            2,
            [new QuestionGrade(answeredId, true), new QuestionGrade(missingId, false)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items[0].Verdict, Is.EqualTo("верно"));
        Assert.That(items[1].Verdict, Is.EqualTo(string.Empty));
        Assert.That(items[1].HasVerdict, Is.False);
        Assert.That(items[1].IsCorrect, Is.False);
        Assert.That(items[1].IsIncorrect, Is.False);
        Assert.That(items[1].AnswerText, Is.EqualTo("—"));
        Assert.That(items[1].HeaderText, Does.Not.Contain("—"));
        Assert.That(items[1].HeaderText, Does.Not.Contain("неверно"));
    }

    [Test]
    public void AttemptAnswersReview_BlankOpenTextHidesVerdict()
    {
        var questionId = Guid.NewGuid();
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Capital?",
                    QuestionType.OpenText,
                    "Paris",
                    [])
            ]);
        var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, "   ")]);
        var grade = new QuizGrade(0, 1, [new QuestionGrade(questionId, false)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items[0].Verdict, Is.EqualTo(string.Empty));
        Assert.That(items[0].HasVerdict, Is.False);
        Assert.That(items[0].AnswerText, Is.EqualTo("—"));
    }

    [Test]
    public void AttemptAnswersReview_KeepsPromptNewlines()
    {
        var questionId = Guid.NewGuid();
        var prompt = "Что выведет программа?\n\n```\nprint(1)\n```";
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    prompt,
                    QuestionType.OpenText,
                    "1",
                    [])
            ]);
        var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, "1")]);
        var grade = new QuizGrade(1, 1, [new QuestionGrade(questionId, true)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items[0].Prompt, Is.EqualTo(prompt));
        Assert.That(items[0].Prompt, Does.Contain('\n'));
        Assert.That(items[0].HeaderText, Does.Contain("print(1)"));
    }

    [Test]
    public void AttemptAnswersReview_MatchingShowsChosenMeaningsNotCanonicalPairs()
    {
        var questionId = Guid.NewGuid();
        var photosynthesisId = Guid.NewGuid();
        var respirationId = Guid.NewGuid();
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Соотнесите термины",
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new QuizSnapshotChoice(
                            photosynthesisId,
                            "photosynthesis",
                            false,
                            "plants make food from light"),
                        new QuizSnapshotChoice(
                            respirationId,
                            "respiration",
                            false,
                            "cells release energy")
                    ])
            ]);
        var submission = new QuizSubmission(
            [new SubmittedAnswer(questionId, [respirationId, photosynthesisId], null)]);
        var grade = new QuizGrade(0, 1, [new QuestionGrade(questionId, false)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items, Has.Count.EqualTo(1));
        Assert.That(items[0].AnswerText, Does.Contain("photosynthesis → cells release energy"));
        Assert.That(items[0].AnswerText, Does.Contain("respiration → plants make food from light"));
        Assert.That(items[0].AnswerText, Does.Not.Contain("photosynthesis → plants make food from light"));
        Assert.That(items[0].AnswerText, Does.Not.Contain("respiration → cells release energy"));
    }

    [Test]
    public void AttemptAnswersReview_MatchingHolesStayOnTheEmptyTerm()
    {
        var questionId = Guid.NewGuid();
        var photosynthesisId = Guid.NewGuid();
        var respirationId = Guid.NewGuid();
        var transpirationId = Guid.NewGuid();
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Соотнесите термины",
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new QuizSnapshotChoice(
                            photosynthesisId,
                            "photosynthesis",
                            false,
                            "plants make food from light"),
                        new QuizSnapshotChoice(
                            respirationId,
                            "respiration",
                            false,
                            "cells release energy"),
                        new QuizSnapshotChoice(
                            transpirationId,
                            "transpiration",
                            false,
                            "water leaves the plant")
                    ])
            ]);
        var submission = new QuizSubmission(
            [new SubmittedAnswer(
                questionId,
                [Guid.Empty, respirationId, photosynthesisId],
                null)]);
        var grade = new QuizGrade(0, 1, [new QuestionGrade(questionId, false)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items, Has.Count.EqualTo(1));
        Assert.That(items[0].AnswerText, Does.Contain("photosynthesis → —"));
        Assert.That(items[0].AnswerText, Does.Contain("respiration → cells release energy"));
        Assert.That(items[0].AnswerText, Does.Contain("transpiration → plants make food from light"));
        Assert.That(items[0].AnswerText, Does.Not.Contain("photosynthesis → cells release energy"));
        Assert.That(items[0].Verdict, Is.EqualTo("неверно"));
    }

    [Test]
    public void AttemptAnswersReview_CompactedMatchingDoesNotZipOntoTerms()
    {
        var questionId = Guid.NewGuid();
        var photosynthesisId = Guid.NewGuid();
        var respirationId = Guid.NewGuid();
        var transpirationId = Guid.NewGuid();
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Соотнесите термины",
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new QuizSnapshotChoice(
                            photosynthesisId,
                            "photosynthesis",
                            false,
                            "plants make food from light"),
                        new QuizSnapshotChoice(
                            respirationId,
                            "respiration",
                            false,
                            "cells release energy"),
                        new QuizSnapshotChoice(
                            transpirationId,
                            "transpiration",
                            false,
                            "water leaves the plant")
                    ])
            ]);
        var submission = new QuizSubmission(
            [new SubmittedAnswer(questionId, [respirationId, photosynthesisId], null)]);
        var grade = new QuizGrade(0, 1, [new QuestionGrade(questionId, false)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items[0].AnswerText, Does.Contain("cells release energy"));
        Assert.That(items[0].AnswerText, Does.Contain("plants make food from light"));
        Assert.That(items[0].AnswerText, Does.Not.Contain("photosynthesis →"));
        Assert.That(items[0].AnswerText, Does.Not.Contain("respiration →"));
    }

    [Test]
    public void AttemptAnswersReview_PartialMultipleChoiceShowsPartialVerdict()
    {
        var questionId = Guid.NewGuid();
        var firstCorrectId = Guid.NewGuid();
        var secondCorrectId = Guid.NewGuid();
        var wrongId = Guid.NewGuid();
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Отметьте гласные.",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    [
                        new QuizSnapshotChoice(firstCorrectId, "A", true, ""),
                        new QuizSnapshotChoice(secondCorrectId, "E", true, ""),
                        new QuizSnapshotChoice(wrongId, "B", false, "")
                    ],
                    Points: 2)
            ]);
        var submission = new QuizSubmission(
            [new SubmittedAnswer(questionId, [firstCorrectId, secondCorrectId, wrongId], null)]);
        var grade = new QuizGrade(1, 2, [new QuestionGrade(questionId, false, 1, 2)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items[0].Verdict, Is.EqualTo("частично (1 из 2)"));
        Assert.That(items[0].IsPartial, Is.True);
        Assert.That(items[0].IsCorrect, Is.False);
        Assert.That(items[0].IsIncorrect, Is.False);
        Assert.That(items[0].HasVerdict, Is.True);
        Assert.That(items[0].HeaderText, Does.Contain("частично (1 из 2)"));
    }

    [Test]
    public void AttemptAnswersReview_LegacyGradeJsonKeepsBinaryVerdicts()
    {
        var questionId = Guid.NewGuid();
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Capital?",
                    QuestionType.OpenText,
                    "Paris",
                    [])
            ]);
        var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, "Lyon")]);
        var gradeJson = """
            {"correct":0,"total":1,"questions":[{"questionId":"QUESTION_ID","isCorrect":false}]}
            """.Replace("QUESTION_ID", questionId.ToString());
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            gradeJson,
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(gradeJson, Does.Not.Contain("earnedPoints"));
        Assert.That(gradeJson, Does.Not.Contain("totalPoints"));
        Assert.That(items[0].Verdict, Is.EqualTo("неверно"));
        Assert.That(items[0].IsPartial, Is.False);
        Assert.That(items[0].IsIncorrect, Is.True);
        Assert.That(items[0].IsCorrect, Is.False);
    }
}
