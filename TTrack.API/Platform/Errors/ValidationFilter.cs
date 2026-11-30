using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;

namespace TTrack.API.Platform.Errors;

/// <summary>
/// Runs the FluentValidation validator (if one is registered) for every action argument before the action runs
/// (CONVENTIONS Rule 8). Errors are keyed by camelCase property path to match the frontend form fields.
/// </summary>
public sealed class ValidationFilter(IServiceProvider services) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var errors = new Dictionary<string, List<string>>();

        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null) continue;
            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (services.GetService(validatorType) is not IValidator validator) continue;

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            foreach (var failure in result.Errors)
            {
                var key = CamelPath(failure.PropertyName);
                if (!errors.TryGetValue(key, out var list)) errors[key] = list = [];
                list.Add(failure.ErrorMessage);
            }
        }

        if (errors.Count > 0)
            throw new AppValidationException(errors.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray()));

        await next();
    }

    private static string CamelPath(string path) =>
        string.Join('.', path.Split('.').Select(p => JsonNamingPolicy.CamelCase.ConvertName(p)));
}
