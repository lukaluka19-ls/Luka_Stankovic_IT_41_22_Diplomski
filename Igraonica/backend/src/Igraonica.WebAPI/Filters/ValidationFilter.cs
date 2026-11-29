using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Igraonica.WebAPI.Filters;

// Pre svake akcije kontrolera proverava ulazne objekte odgovarajucim FluentValidation validatorom.
public class ValidationFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null)
                continue;

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator)
                continue;

            var result = await validator.ValidateAsync(
                new ValidationContext<object>(argument), context.HttpContext.RequestAborted);

            if (result.IsValid)
                continue;

            var errors = result.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

            var problem = new ValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Neispravan zahtev",
                Detail = result.Errors[0].ErrorMessage,
                Instance = context.HttpContext.Request.Path,
            };
            problem.Extensions["errorCode"] = "VALIDATION_FAILED";

            context.Result = new BadRequestObjectResult(problem)
            {
                ContentTypes = { "application/problem+json" },
            };
            return;
        }

        await next();
    }
}
