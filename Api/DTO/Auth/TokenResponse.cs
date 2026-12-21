namespace Api.DTO.Auth;

/// <param name="AccessToken">Access token for Bearer authentication.</param>
/// <param name="ExpiresAtUtc">Token expiration time in UTC.</param>
public sealed record TokenResponse(string AccessToken, DateTime ExpiresAtUtc);
