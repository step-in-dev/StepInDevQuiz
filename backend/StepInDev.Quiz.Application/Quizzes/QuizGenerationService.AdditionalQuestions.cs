using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed partial class QuizGenerationService
{
    public async Task<GeneratedQuestionsResult> GenerateAdditionalQuestions(
        QuizQuestionAdditionRequest request,
        LlmSettings settings,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.ExistingQuiz);
        ArgumentNullException.ThrowIfNull(settings);

        var remainingCapacity = QuizLimits.MaxQuestionsPerQuiz - request.ExistingQuiz.Questions.Count;
        if (remainingCapacity <= 0)
        {
            throw new QuizGenerationException(
                $"В тесте уже максимум вопросов ({QuizLimits.MaxQuestionsPerQuiz}).");
        }

        var questionTypes = request.QuestionTypes & QuizGenerationQuestionTypes.All;
        if (questionTypes == QuizGenerationQuestionTypes.None)
        {
            throw new QuizGenerationException("Выберите хотя бы один тип вопросов.");
        }

        var usableExisting = QuizQuestionAdditionPrompt.GetUsableQuestions(request.ExistingQuiz);
        var prompt = request.Prompt?.Trim() ?? string.Empty;
        if (prompt.Length == 0 && usableExisting.Count == 0)
        {
            throw new QuizGenerationException("Опишите, какие вопросы нужно добавить.");
        }

        var configured = LlmGenerationHelper.RequireConfigured(settings);
        var questionCount = ClampAdditionalQuestionCount(request.QuestionCount, remainingCapacity);
        var materialSession = LlmGenerationHelper.CreateMaterialSession(request.Materials, toolProgress);
        var alreadyPresentOnceTypes = usableExisting.Any(question => question.Type == QuestionType.Matching)
            ? QuizGenerationQuestionTypes.Matching
            : QuizGenerationQuestionTypes.None;
        var additionRequest = request with { Prompt = prompt, QuestionTypes = questionTypes };
        var systemPrompt = QuizQuestionAdditionPrompt.BuildSystemPrompt(
            materialSession.HasMaterials,
            materialSession.TeacherInstructions,
            request.AssignPoints,
            matchingAtMostOnce: questionTypes != QuizGenerationQuestionTypes.Matching);
        var questionPlan = QuizQuestionPlan.BuildQuestionPlan(
            questionCount,
            questionTypes,
            alreadyPresentOnceTypes,
            request.Difficulty,
            request.AssignPoints);
        var existingContext = QuizQuestionAdditionPrompt.FormatExistingQuizContext(
            request.ExistingQuiz,
            usableExisting,
            request.AssignPoints);
        var userPrompt = QuizQuestionAdditionPrompt.BuildUserPrompt(
            additionRequest,
            questionCount,
            materialSession,
            alreadyPresentOnceTypes,
            questionPlan,
            existingContext);
        var completionRequest = new LlmCompletionRequest(
            systemPrompt, userPrompt, configured, materialSession.Tools, toolProgress);
        var draft = await LlmGenerationHelper.CompleteWithRepairAsync(
            _chatClient,
            completionRequest,
            content => GeneratedQuizDraftParser.ParseAdditionalQuestionsDraft(
                content,
                questionCount,
                request.AssignPoints),
            LlmRepairKind.AdditionalQuestions,
            cancellationToken);

        var audited = await GeneratedQuizAuditor.AuditDraftsAsync(
            draft.Slots,
            _chatClient,
            configured,
            new QuizAuditOptions(
                toolProgress,
                materialSession.TeacherInstructions,
                CalibratePoints: request.AssignPoints,
                Difficulty: request.Difficulty,
                Context: new QuizAuditContext(
                    Topic: prompt.Length > 0 ? prompt : request.ExistingQuiz.Title?.Trim(),
                    QuestionPlan: QuizQuestionPlan.BuildQuestionPlan(
                        questionCount,
                        questionTypes,
                        alreadyPresentOnceTypes),
                    MaterialExcerpts: materialSession.CapturedMaterialExcerpts,
                    ExistingQuestions: AuditorExistingQuestions(
                        request.ExistingQuiz,
                        usableExisting,
                        existingContext,
                        request.AssignPoints))),
            cancellationToken);
        var questions = CollectSurvivingQuestions(
            audited,
            draft.Slots,
            GeneratedQuizDraftParser.EmptyAdditionalQuestionsMessage);
        return new GeneratedQuestionsResult(questions, questionCount);
    }

    private static string? AuditorExistingQuestions(
        QuizContent existingQuiz,
        IReadOnlyList<QuestionContent> usableExisting,
        string existingContext,
        bool assignPoints)
    {
        if (string.IsNullOrWhiteSpace(existingContext))
        {
            return null;
        }

        return assignPoints
            ? QuizQuestionAdditionPrompt.FormatExistingQuizContext(existingQuiz, usableExisting)
            : existingContext;
    }

    public static int ClampAdditionalQuestionCount(int questionCount, int maxAllowed)
    {
        var cap = Math.Clamp(maxAllowed, 0, MaxQuestionCount);
        if (cap == 0)
        {
            return 0;
        }

        if (questionCount <= 0)
        {
            return Math.Min(DefaultAdditionalQuestionCount, cap);
        }

        return Math.Clamp(questionCount, MinQuestionCount, cap);
    }
}
