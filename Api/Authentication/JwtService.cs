using Api.DTO.Auth;
using Api.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Api.Authentication;

public sealed class JwtService(IOptions<JwtOptions> options)
{
    private readonly JwtOptions settings = options.Value;
    private readonly SymmetricSecurityKey key = new(Convert.FromBase64String(options.Value.Key));

    public TokenValidationParameters Validation => new()
    {
        ValidIssuer = settings.Issuer,
        ValidAudience = settings.Audience,
        NameClaimType = "name",
        RoleClaimType = "role",
        IssuerSigningKey = key,
        ValidateIssuerSigningKey = true,
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.FromSeconds(15)
    };

    public TokenResponse Issue(Guid userId, string userName)
    {
        var expires = DateTime.UtcNow.AddMinutes(settings.LifetimeMinutes);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            Expires = expires,
            Claims = new Dictionary<string, object> { ["sub"] = userId.ToString(), ["name"] = userName },
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        });
        return new(token, expires);
    }
}
