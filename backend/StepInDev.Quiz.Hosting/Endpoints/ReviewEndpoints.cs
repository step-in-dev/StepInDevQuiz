using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Hosting.StudentHost;

namespace StepInDev.Quiz.Hosting.Endpoints;

public static class ReviewEndpoints
{
    public static IEndpointRouteBuilder MapReviewEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var filter = new QuizExceptionEndpointFilter();
        var review = endpoints.MapGroup("/").AddEndpointFilter(EnforceReviewAccess).AddEndpointFilter(filter);
        review.MapGet("/review/{quizId:guid}", GetReviewPage);
        review.MapGet("/api/review/quizzes/{quizId:guid}", GetReport);
        review.MapGet("/api/review/quizzes/{quizId:guid}/images/{imageId}", GetImage);
        return endpoints;
    }

    private static IResult GetReviewPage(
        Guid quizId,
        string? question,
        string? sort,
        HttpContext httpContext,
        IWebHostEnvironment environment)
    {
        var accessToken = httpContext.RequestServices.GetRequiredService<ReviewAccessToken>();
        Guid? questionId = Guid.TryParse(question, out var parsed) ? parsed : null;
        var hardestFirst = string.Equals(sort, "hardest", StringComparison.OrdinalIgnoreCase);
        return Html(
            httpContext,
            ReviewPages.Review(
                quizId,
                accessToken.Value,
                PlayerScriptVersion(environment),
                questionId,
                hardestFirst));
    }

    private static async Task<IResult> GetReport(
        Guid quizId,
        HttpContext httpContext,
        IQuizAnalyticsService analytics,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store, no-cache";
        return Results.Ok(await analytics.GetReport(quizId, cancellationToken));
    }

    private static async Task<IResult> GetImage(
        Guid quizId,
        string imageId,
        HttpContext httpContext,
        IQuizAnalyticsService analytics,
        CancellationToken cancellationToken)
    {
        var image = await analytics.GetImage(quizId, imageId, cancellationToken);
        httpContext.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return Results.File(image.Data, image.ContentType);
    }

    private static IResult Html(HttpContext httpContext, string body)
    {
        httpContext.Response.Headers.CacheControl = "no-store, no-cache";
        return Results.Content(body, "text/html; charset=utf-8");
    }

    private static string PlayerScriptVersion(IWebHostEnvironment environment)
    {
        var path = Path.Combine(environment.ContentRootPath, "wwwroot", "player.iife.js");
        return File.Exists(path)
            ? File.GetLastWriteTimeUtc(path).Ticks.ToString(CultureInfo.InvariantCulture)
            : "0";
    }

    private static async ValueTask<object?> EnforceReviewAccess(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;
        if (!IsAllowed(httpContext))
        {
            return Results.NotFound();
        }

        return await next(context);
    }

    private static bool IsAllowed(HttpContext httpContext)
    {
        var remote = httpContext.Connection.RemoteIpAddress;
        if (remote is null || !IPAddress.IsLoopback(remote))
        {
            return false;
        }

        var expected = httpContext.RequestServices.GetRequiredService<ReviewAccessToken>();
        var actual = httpContext.Request.Headers[ReviewAccessToken.HeaderName].FirstOrDefault()
            ?? httpContext.Request.Query[ReviewAccessToken.QueryName].FirstOrDefault();
        return expected.Equals(actual);
    }
}
