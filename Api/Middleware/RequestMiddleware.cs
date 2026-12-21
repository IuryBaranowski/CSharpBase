using System.Diagnostics;
using Api.Options;
using Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Api.Middleware;

public sealed class RequestMiddleware(RequestDelegate next, ILogger<RequestMiddleware> logger,
    IOptions<CorrelationIdOptions> options)
{
    public async Task InvokeAsync(HttpContext context, ICurrentUser user)
    {
        var start = Stopwatch.GetTimestamp();
        var header = options.Value.HeaderName;
        var id = Guid.TryParse(context.Request.Headers[header], out var supplied) ? supplied : Guid.NewGuid();
        context.TraceIdentifier = id.ToString();
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers[header] = context.TraceIdentifier;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers.CacheControl = "no-store";
            return Task.CompletedTask;
        });

        using var scope = logger.BeginScope("CorrelationId={CorrelationId}", context.TraceIdentifier);
        try
        {
            await next(context);
        }
        finally
        {
            var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "(no matching route)";
            logger.LogInformation("{Method} {Route} {StatusCode} in {ElapsedMs} ms, user {UserId}",
                context.Request.Method, route, context.Response.StatusCode,
                Stopwatch.GetElapsedTime(start).TotalMilliseconds, user.Id);
        }
    }
}
