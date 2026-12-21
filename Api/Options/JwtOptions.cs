using System.ComponentModel.DataAnnotations;

namespace Api.Options;

public sealed class JwtOptions
{
    [Required] public string Issuer { get; init; } = "";
    [Required] public string Audience { get; init; } = "";
    [Required] public string Key { get; init; } = "";
    [Range(1, 1440)] public int LifetimeMinutes { get; init; } = 30;

    public bool HasValidKey()
    {
        if (string.IsNullOrWhiteSpace(Key)) return false;
        try { return Convert.FromBase64String(Key).Length >= 32; }
        catch (FormatException) { return false; }
    }
}
