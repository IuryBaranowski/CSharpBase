using System.ComponentModel.DataAnnotations;

namespace Api.Options;

public sealed class CorsSettings
{
    public string[] AllowedOrigins { get; init; } = [];
}

public sealed class RateLimitSettings
{
    [Range(1, 1000000)] public int GlobalPermitLimit { get; init; } = 120;
    [Range(1, 1000000)] public int LoginPermitLimit { get; init; } = 10;
    [Range(1, 86400)] public int WindowSeconds { get; init; } = 60;
}

public sealed class CorrelationIdOptions
{
    [Required, RegularExpression(@"[Xx]-[a-zA-Z0-9-]{1,62}")]
    public string HeaderName { get; init; } = "X-Correlation-ID";
}

public sealed class CompressionSettings
{
    public bool EnableForHttps { get; init; }
}
