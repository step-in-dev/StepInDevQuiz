using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using StepInDev.Quiz.Application;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Hosting.StudentHost;

namespace StepInDev.Quiz.Hosting.Endpoints;

public static class QuizEndpoints
{
    private const string NoStoreCacheControl = "no-store, no-cache";

    public static IEndpointRouteBuilder MapQuizEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var filter = new QuizExceptionEndpointFilter();

        var api = endpoints.MapGroup("/api/quizzes").AddEndpointFilter(filter);
        api.MapGet("/{code}", GetStudentDocument);
        api.MapGet("/{code}/images/{imageId}", GetImage);
        api.MapPost("/{code}/submit", Submit);
        api.MapPost("/{code}/progress", SaveProgress);
        api.MapGet("/{code}/taking", GetTakingSettings);
        api.MapPost("/{code}/attempts", CreateAttempt);

        endpoints.MapGet("/health", () => Results.Ok(new HealthStatusResponse("ok")))
            .AddEndpointFilter(filter);

        var host = endpoints.MapGroup("/").AddEndpointFilter(filter);
        host.MapGet("/", Index);
        host.MapPost("/join", Join);
        host.MapGet("/take/{code}", Take);

        var crosswords = endpoints.MapGroup("/api/crosswords").AddEndpointFilter(filter);
        crosswords.MapGet("/{code}", GetStudentCrossword);

        var typing = endpoints.MapGroup("/api/typing").AddEndpointFilter(filter);
        typing.MapGet("/texts/{code}", GetStudentTypingText);
        typing.MapGet("/texts/{code}/taking", GetTypingTakingSettings);
        typing.MapPost("/texts/{code}/attempts", CreateTypingAttempt);
        typing.MapPost("/texts/{code}/progress", SaveTypingProgress);
        typing.MapPost("/texts/{code}/submit", SubmitTypingAttempt);
        typing.MapGet("/catalog/{code}", GetStudentTypingCatalog);
        typing.MapGet("/catalog/{code}/texts/{itemId}", GetStudentTypingCatalogText);

        return endpoints;
    }

    private static async Task<IResult> GetStudentTypingText(
        string code,
        Guid? attemptId,
        HttpContext httpContext,
        ITypingTakingService taking,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = NoStoreCacheControl;
        return Results.Ok(await taking.GetStudentText(code, attemptId, cancellationToken));
    }

    private static async Task<IResult> GetTypingTakingSettings(
        string code,
        HttpContext httpContext,
        ITypingAttemptService attempts,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = NoStoreCacheControl;
        return Results.Ok(await attempts.GetTakingSettings(code, cancellationToken));
    }

    private static async Task<IResult> CreateTypingAttempt(
        string code,
        CreateAttemptRequest request,
        HttpContext httpContext,
        ITypingAttemptService attempts,
        ClientHostNameResolver hostNames,
        CancellationToken cancellationToken)
    {
        var ip = ClientIp.From(httpContext);
        var created = await attempts.CreateAttempt(code, request, ip, cancellationToken);
        hostNames.EnqueueTyping(created.AttemptId, ip);
        return Results.Ok(created);
    }

    private static async Task<IResult> SaveTypingProgress(
        string code,
        TypingProgressRequest request,
        HttpContext httpContext,
        ITypingAttemptService attempts,
        ClientHostNameResolver hostNames,
        CancellationToken cancellationToken)
    {
        var ip = ClientIp.From(httpContext);
        if (await attempts.SaveProgress(code, request, ip, cancellationToken))
        {
            hostNames.EnqueueTyping(request.AttemptId, ip);
        }

        return Results.NoContent();
    }

    private static async Task<IResult> SubmitTypingAttempt(
        string code,
        TypingSubmitRequest request,
        HttpContext httpContext,
        ITypingAttemptService attempts,
        ClientHostNameResolver hostNames,
        CancellationToken cancellationToken)
    {
        var ip = ClientIp.From(httpContext);
        var response = await attempts.Submit(code, request, ip, cancellationToken);
        hostNames.EnqueueTyping(request.AttemptId, ip, bypassMissCache: true);
        return Results.Ok(response);
    }

    private static async Task<IResult> GetStudentTypingCatalog(
        string code,
        HttpContext httpContext,
        ITypingTakingService taking,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = NoStoreCacheControl;
        return Results.Ok(await taking.GetStudentCatalog(code, cancellationToken));
    }

    private static async Task<IResult> GetStudentTypingCatalogText(
        string code,
        string itemId,
        HttpContext httpContext,
        ITypingTakingService taking,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = NoStoreCacheControl;
        return Results.Ok(await taking.GetStudentCatalogText(code, itemId, cancellationToken));
    }

    private static async Task<IResult> GetStudentCrossword(
        string code,
        HttpContext httpContext,
        ICrosswordTakingService taking,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = NoStoreCacheControl;
        return Results.Ok(await taking.GetStudentDocument(code, cancellationToken));
    }

    private static async Task<IResult> GetStudentDocument(
        string code,
        Guid? attemptId,
        HttpContext httpContext,
        IQuizTakingService taking,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = NoStoreCacheControl;
        return Results.Ok(await taking.GetStudentDocument(code, attemptId, cancellationToken));
    }

    private static async Task<IResult> GetImage(
        string code,
        string imageId,
        HttpContext httpContext,
        IQuizTakingService taking,
        CancellationToken cancellationToken)
    {
        var image = await taking.GetImage(code, imageId, cancellationToken);
        httpContext.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return Results.File(image.Data, image.ContentType);
    }

    private static async Task<IResult> Submit(
        string code,
        QuizSubmission submission,
        HttpContext httpContext,
        IQuizTakingService taking,
        ClientHostNameResolver hostNames,
        CancellationToken cancellationToken)
    {
        var ip = ClientIp.From(httpContext);
        var grade = await taking.Grade(code, submission, ip, cancellationToken);
        if (submission.AttemptId is Guid attemptId)
        {
            hostNames.Enqueue(attemptId, ip, bypassMissCache: true);
        }

        return Results.Ok(grade);
    }

    private static async Task<IResult> SaveProgress(
        string code,
        QuizSubmission submission,
        HttpContext httpContext,
        IQuizTakingService taking,
        ClientHostNameResolver hostNames,
        CancellationToken cancellationToken)
    {
        var ip = ClientIp.From(httpContext);
        await taking.SaveProgress(code, submission, ip, cancellationToken);
        if (submission.AttemptId is Guid attemptId)
        {
            hostNames.Enqueue(attemptId, ip);
        }

        return Results.NoContent();
    }

    private static async Task<IResult> GetTakingSettings(
        string code,
        HttpContext httpContext,
        IQuizAttemptService attempts,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = NoStoreCacheControl;
        return Results.Ok(await attempts.GetTakingSettings(code, cancellationToken));
    }

    private static async Task<IResult> CreateAttempt(
        string code,
        CreateAttemptRequest request,
        HttpContext httpContext,
        IQuizAttemptService attempts,
        ClientHostNameResolver hostNames,
        CancellationToken cancellationToken)
    {
        var ip = ClientIp.From(httpContext);
        var created = await attempts.CreateAttempt(code, request, ip, cancellationToken);
        hostNames.Enqueue(created.AttemptId, ip);
        return Results.Ok(created);
    }

    private static IResult Index(HttpContext httpContext, IWebHostEnvironment environment)
    {
        return Html(httpContext, StudentPages.Index(PlayerAssetVersion.Read(environment)));
    }

    private static async Task<IResult> Join(
        HttpRequest request,
        IJoinCodeService joinCodes,
        IWebHostEnvironment environment,
        CancellationToken cancellationToken)
    {
        var form = await request.ReadFormAsync(cancellationToken);
        var entered = form["code"].ToString().Trim();
        var normalized = JoinCode.TryNormalize(entered);
        if (normalized is null)
        {
            return Html(
                request.HttpContext,
                StudentPages.Index(PlayerAssetVersion.Read(environment), "Введите код из 5 или 6 символов.", entered));
        }

        var target = await joinCodes.Resolve(normalized, cancellationToken);
        if (target is JoinCodeTarget.None)
        {
            return Html(
                request.HttpContext,
                StudentPages.Index(
                    PlayerAssetVersion.Read(environment),
                    "Задание с таким кодом не найдено.",
                    normalized));
        }

        return Results.Redirect($"/take/{normalized}");
    }

    private static async Task<IResult> Take(
        string code,
        HttpContext httpContext,
        IJoinCodeService joinCodes,
        IWebHostEnvironment environment,
        CancellationToken cancellationToken)
    {
        var normalized = JoinCode.TryNormalize(code);
        if (normalized is null)
        {
            return Html(
                httpContext,
                StudentPages.Index(PlayerAssetVersion.Read(environment), "Введите код из 5 или 6 символов.", code?.Trim()));
        }

        var target = await joinCodes.Resolve(normalized, cancellationToken);
        var version = PlayerAssetVersion.Read(environment);
        return target switch
        {
            JoinCodeTarget.Quiz => Html(httpContext, StudentPages.Take(normalized, version)),
            JoinCodeTarget.Crossword => Html(httpContext, StudentPages.TakeCrossword(normalized, version)),
            JoinCodeTarget.TypingText => Html(httpContext, StudentPages.TakeTyping(normalized, version)),
            JoinCodeTarget.TypingCatalog => Html(httpContext, StudentPages.TakeTypingCatalog(normalized, version)),
            _ => Html(
                httpContext,
                StudentPages.Index(version, "Задание с таким кодом не найдено.", normalized))
        };
    }

    private static IResult Html(HttpContext httpContext, string body)
    {
        httpContext.Response.Headers.CacheControl = NoStoreCacheControl;
        return Results.Content(body, "text/html; charset=utf-8");
    }
}
