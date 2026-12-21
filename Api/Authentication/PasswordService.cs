using System.Security.Cryptography;
using Domain.Entities;
using Domain.Services;
using Microsoft.AspNetCore.Identity;

namespace Api.Authentication;

internal sealed class PasswordService : IPasswordService
{
    private readonly PasswordHasher<User> hasher = new();
    private readonly User placeholder = new() { UserName = "", PasswordHash = "" };

    public PasswordService()
    {
        placeholder.PasswordHash = Hash(placeholder, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
    }

    public string Hash(User user, string password) => hasher.HashPassword(user, password);

    public bool Verify(User? user, string password)
    {
        var candidate = user ?? placeholder;
        var result = hasher.VerifyHashedPassword(candidate, candidate.PasswordHash, password);
        return user != null && result != PasswordVerificationResult.Failed;
    }
}
