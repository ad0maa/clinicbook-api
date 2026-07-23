using ClinicBook.Application;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBook.Api;

public class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflict"),
            RuleViolationException => (StatusCodes.Status422UnprocessableEntity, "Business rule violated"),
            UnauthorizedException => (StatusCodes.Status401Unauthorized, "Not authenticated"),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Not permitted"),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred"),
        };

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception");

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = title,
            // Never leak internals on 500s
            Detail = status == StatusCodes.Status500InternalServerError ? null : exception.Message,
        }, ct);
        return true;
    }
}
