using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Hosting.Filters;

public sealed class QuizExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        IActionResult? result = context.Exception switch
        {
            QuizNotFoundException ex => new NotFoundObjectResult(new { error = ex.Message }),
            QuizAttemptConflictException ex => new ConflictObjectResult(new { error = ex.Message }),
            QuizAttemptInvalidException ex => new BadRequestObjectResult(new { error = ex.Message }),
            QuizNotReadyException ex => new BadRequestObjectResult(new
            {
                error = ex.Message,
                issues = ex.Issues.Select(issue => new
                {
                    questionId = issue.QuestionId,
                    questionNumber = issue.QuestionNumber,
                    message = issue.Message
                })
            }),
            _ => null
        };

        if (result is null)
        {
            return;
        }

        context.Result = result;
        context.ExceptionHandled = true;
    }
}
