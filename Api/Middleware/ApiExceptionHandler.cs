using Domain.Exceptions;
using Domain.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Api.Middleware;

internal sealed class ApiExceptionHandler(IProblemDetailsService problems, ILogger<ApiExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = 499;
            return true;
        }
        var status = exception switch
        {
            ValidationException or RequestValidationException => 400,
            UnauthorizedException => 401,
            ForbiddenException => 403,
            NotFoundException or KeyNotFoundException => 404,
            ConflictException or DbUpdateConcurrencyException => 409,
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } => 409,
            BusinessException => 422,
            OperationCanceledException or TimeoutException => 504,
            _ => 500
        };

        if (status >= 500)
        {
            var user = context.RequestServices.GetRequiredService<ICurrentUser>();
            // Avoid logging messages, SQL values, connection strings or request bodies.
            logger.LogError("Error {Type}, cause {Cause}, route {Method} {Route}, user {UserId}, correlation ID {CorrelationId}, stack trace {Stack}, inner stack trace {InnerStack}",
                exception.GetType().FullName, exception.GetBaseException().GetType().FullName,
                context.Request.Method, context.GetEndpoint()?.DisplayName ?? "unavailable",
                user.Id, context.TraceIdentifier, exception.StackTrace, exception.InnerException?.StackTrace);
        }

        ProblemDetails problem = exception is ValidationException validation
            ? new HttpValidationProblemDetails(validation.Errors.GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray()))
            : new ProblemDetails();
        problem.Status = status;
        problem.Title = exception switch
        {
            DomainException domain => domain.Message,
            ValidationException => "Invalid request data.",
            KeyNotFoundException => "Record not found.",
            _ when status == 409 => "A conflict occurred while saving the record.",
            _ when status == 504 => "The request timed out.",
            _ => "Internal server error."
        };
        context.Response.StatusCode = status;
        await ApiProblems.WriteAsync(context, problems, problem);
        return true;
    }
}
