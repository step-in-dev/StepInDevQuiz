using Microsoft.AspNetCore.Http;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Hosting.Endpoints;

public sealed class QuizExceptionEndpointFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (QuizNotFoundException ex)
        {
            return Results.NotFound(new ApiErrorResponse(ex.Message));
        }
        catch (CrosswordNotFoundException ex)
        {
            return Results.NotFound(new ApiErrorResponse(ex.Message));
        }
        catch (QuizAttemptConflictException ex)
        {
            return Results.Conflict(new ApiErrorResponse(ex.Message));
        }
        catch (QuizAttemptInvalidException ex)
        {
            return Results.BadRequest(new ApiErrorResponse(ex.Message));
        }
        catch (QuizNotReadyException ex)
        {
            return Results.BadRequest(new QuizNotReadyErrorResponse(
                ex.Message,
                ex.Issues
                    .Select(issue => new QuizNotReadyIssueResponse(
                        issue.QuestionId,
                        issue.QuestionNumber,
                        issue.Message))
                    .ToList()));
        }
    }
}
