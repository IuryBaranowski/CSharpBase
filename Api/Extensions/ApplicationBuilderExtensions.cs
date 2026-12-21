using Api.Middleware;
using Repository;

namespace Api.Extensions;

public static class ApplicationBuilderExtensions
{
    public static void ConfigureApplication(this WebApplication app)
    {
        if (app.Configuration.GetSection("Proxy:TrustedProxies").GetChildren().Any())
            app.UseForwardedHeaders();
        app.UseMiddleware<RequestMiddleware>();
        app.UseExceptionHandler();
        app.UseStatusCodePages(ctx => ApiProblems.WriteAsync(ctx.HttpContext,
            ctx.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>()));
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
            app.UseHttpsRedirection();
        }

        app.UseRouting();
        app.UseCors();
        app.UseRateLimiter();
        app.UseResponseCompression();
        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.MapGet("/health/live", () => Results.Ok(new { status = "ok" }))
            .AllowAnonymous().DisableRateLimiting().WithSummary("Check whether the API is running");
        foreach (var path in new[] { "/health", "/health/ready" })
            app.MapGet(path, Ready).AllowAnonymous().WithSummary("Check API and database readiness")
                .Produces(200).ProducesProblem(503);
    }

    private static async Task<IResult> Ready(AppDbContext db, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            if (await db.Database.CanConnectAsync(timeout.Token)) return Results.Ok(new { status = "ok" });
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
        return Results.Problem(statusCode: 503, title: "The database is unavailable.");
    }
}
