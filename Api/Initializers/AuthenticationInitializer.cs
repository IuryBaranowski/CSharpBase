using Api.Authentication;
using Api.Options;
using Api.Resources;
using Domain.Interfaces;
using Domain.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace Api.Initializers;

internal static class AuthenticationInitializer
{
    internal static void AddLocalAuthentication(this IServiceCollection services)
    {
        services.AddOptions<JwtOptions>().BindConfiguration("Jwt").ValidateDataAnnotations()
            .Validate(o => o.HasValidKey(), "Jwt:Key must contain at least 32 bytes encoded in Base64.")
            .ValidateOnStart();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddSingleton<IPasswordService, PasswordService>();
        services.AddSingleton<JwtService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<JwtService>((options, jwt) =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = jwt.Validation;
            });
        services.AddAuthorization(options =>
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }
}
