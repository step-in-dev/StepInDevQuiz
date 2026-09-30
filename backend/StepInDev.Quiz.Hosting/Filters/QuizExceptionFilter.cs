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
            QuizHasNoQuestionsException ex => new BadRequestObjectResult(new { error = ex.Message }),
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
