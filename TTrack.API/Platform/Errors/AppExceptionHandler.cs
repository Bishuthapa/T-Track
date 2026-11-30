using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace TTrack.API.Platform.Errors;

/// <summary>Turns <see cref="AppException"/> into ProblemDetails; anything else is a 500 with no internals leaked.</summary>
public sealed class AppExceptionHandler(IProblemDetailsService problemDetails, ILogger<AppExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        ProblemDetails problem;
        if (exception is AppException app)
        {
            problem = app is AppValidationException v
                ? new ValidationProblemDetails(v.Errors) { Title = app.Title, Detail = app.Detail(), Status = app.Status }
                : new ProblemDetails { Title = app.Title, Detail = app.Detail(), Status = app.Status };
        }
        else
        {
            logger.LogError(exception, "Unhandled exception on {Method} {Path}", http.Request.Method, http.Request.Path);
            problem = new ProblemDetails
            {
                Title = "Something went wrong",
                Detail = "An unexpected error occurred. It has been logged.",
                Status = StatusCodes.Status500InternalServerError,
            };
        }

        http.Response.StatusCode = problem.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = problem,
            Exception = exception,
        });
    }
}

internal static class AppExceptionExtensions
{
    public static string Detail(this AppException e) => e.Message;
}
