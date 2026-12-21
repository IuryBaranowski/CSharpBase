using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Api.Middleware;

internal static class ApiProblems
{
    internal static void Customize(HttpContext http, ProblemDetails problem)
    {
        var status = problem.Status ?? http.Response.StatusCode;
        problem.Extensions["correlationId"] = http.TraceIdentifier;
        problem.Extensions["code"] = status switch
        {
            400 => "VALIDATION_ERROR",
            401 => "UNAUTHORIZED",
            403 => "FORBIDDEN",
            404 => "NOT_FOUND",
            409 => "CONFLICT",
            422 => "BUSINESS_ERROR",
            429 => "RATE_LIMITED",
            500 => "INTERNAL_ERROR",
            503 => "NOT_READY",
            504 => "TIMEOUT",
            _ => $"HTTP_{status}"
        };
        if (status == 400) problem.Title = "Invalid request data.";
    }

    internal static async Task WriteAsync(HttpContext http, IProblemDetailsService service, ProblemDetails? problem = null)
    {
        var status = http.Response.StatusCode;
        problem ??= new ProblemDetails { Status = status, Title = ReasonPhrases.GetReasonPhrase(status) };
        Customize(http, problem);
        if (!await service.TryWriteAsync(new() { HttpContext = http, ProblemDetails = problem }))
            await http.Response.WriteAsJsonAsync(problem, problem.GetType(), options: null,
                contentType: "application/problem+json", cancellationToken: http.RequestAborted);
    }
}
