namespace Api.DTO.Auth;

/// <param name="UserName">Local username, up to 100 characters.</param>
/// <param name="Password">Password, up to 256 characters.</param>
public sealed record LoginRequest(string? UserName, string? Password);
