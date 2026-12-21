using Api.DTO.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Api.Initializers;
using Api.Middleware;
using Api.Validators;
using FluentValidation;
using Microsoft.OpenApi;

namespace Api.Extensions;

public static class ServiceCollectionExtensions
{
    public static void AddApi(this IServiceCollection services)
    {
        services.AddLocalAuthentication();
        services.AddHttpPolicies();
        services.AddScoped<IValidator<LoginRequest>, LoginRequestValidator>();
        services.AddExceptionHandler<ApiExceptionHandler>();
        services.AddControllers().ConfigureApiBehaviorOptions(options =>
        {
            options.InvalidModelStateResponseFactory = ctx =>
            {
                var errors = ctx.ModelState.Where(x => x.Value?.Errors.Count > 0)
                    .ToDictionary(x => x.Key, x => new[] { "The value is missing or invalid." });
                var problem = new HttpValidationProblemDetails(errors) { Status = 400 };
                ApiProblems.Customize(ctx.HttpContext, problem);
                return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
            };
        });
        services.AddProblemDetails(options => options.CustomizeProblemDetails = problem =>
            ApiProblems.Customize(problem.HttpContext, problem.ProblemDetails));
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "CSharpBase",
                Version = "v1",
                Description = "This API uses JWT authentication. Send a POST request to /auth/login to obtain a token."
            });
            options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "Api.xml"));
            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT"
            });
            options.OperationFilter<AuthenticationOperationFilter>();
        });
    }
}

internal sealed class AuthenticationOperationFilter : Swashbuckle.AspNetCore.SwaggerGen.IOperationFilter
{
    public void Apply(OpenApiOperation operation, Swashbuckle.AspNetCore.SwaggerGen.OperationFilterContext context)
    {
        if (context.ApiDescription.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any()) return;
        operation.Security = [new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", context.Document)] = []
        }];
    }
}
