using Api.Authentication;
using Api.DTO.Auth;
using Domain.Exceptions;
using Domain.Interfaces;
using Domain.Services;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers;

[Route("auth")]
public sealed class AuthController(ICurrentUser currentUser, IUserService users, JwtService jwt,
    IValidator<LoginRequest> validator) : BaseController(currentUser)
{
    /// <summary>Validate local credentials and issue a JWT.</summary>
    /// <remarks>Example request: {"userName":"admin","password":"local-password"}</remarks>
    [ProducesResponseType<TokenResponse>(200)]
    [ProducesResponseType<HttpValidationProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(429)]
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<ActionResult<TokenResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await validator.ValidateAsync(request, ct);
        if (!result.IsValid) throw new ValidationException(result.Errors);

        var name = request.UserName!.Trim().ToUpperInvariant();
        var id = await users.AuthenticateAsync(name, request.Password!, ct)
            ?? throw new UnauthorizedException("Invalid username or password.");
        return Ok(jwt.Issue(id, name));
    }
}
