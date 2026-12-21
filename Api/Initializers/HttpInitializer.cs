using Microsoft.AspNetCore.HttpOverrides;
using System.Net;
using System.Threading.RateLimiting;
using Api.Options;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Options;

namespace Api.Initializers;

internal static class HttpInitializer
{
    internal static void AddHttpPolicies(this IServiceCollection services)
    {
        services.AddOptions<ForwardedHeadersOptions>().Configure<IConfiguration>((options, configuration) =>
        {
            var proxies = configuration.GetSection("Proxy:TrustedProxies").Get<string[]>() ?? [];
            if (proxies.Length == 0) return;
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            foreach (var address in proxies)
                options.KnownProxies.Add(IPAddress.Parse(address));
        }).ValidateOnStart();

        services.AddOptions<CorrelationIdOptions>().BindConfiguration("CorrelationId")
            .ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<CorsSettings>().BindConfiguration("Cors")
            .Validate(o => o.AllowedOrigins.All(IsOrigin), "Specify complete HTTP or HTTPS origins without a path or trailing slash.")
            .ValidateOnStart();
        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IOptions<CorsSettings>>((options, settings) =>
        {
            var origins = settings.Value.AllowedOrigins;
            if (origins.Length > 0)
                options.AddDefaultPolicy(policy => policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod());
        });

        services.AddOptions<CompressionSettings>().BindConfiguration("Compression");
        services.AddResponseCompression();
        services.AddOptions<ResponseCompressionOptions>().Configure<IOptions<CompressionSettings>>((options, settings) =>
        {
            options.EnableForHttps = settings.Value.EnableForHttps;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
        });

        services.AddOptions<RateLimitSettings>().BindConfiguration("RateLimit")
            .ValidateDataAnnotations().ValidateOnStart();
        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>().Configure<IOptions<RateLimitSettings>>((options, settings) =>
        {
            var limits = settings.Value;
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(
                context => Partition(context, limits.GlobalPermitLimit, limits.WindowSeconds));
            options.AddPolicy("login", context => Partition(context, limits.LoginPermitLimit, limits.WindowSeconds));
        });
    }

    private static bool IsOrigin(string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" &&
        uri.GetLeftPart(UriPartial.Authority).Equals(origin, StringComparison.OrdinalIgnoreCase) &&
        string.IsNullOrEmpty(uri.UserInfo) && !uri.Host.Contains('*');

    private static RateLimitPartition<string> Partition(HttpContext context, int limit, int seconds) =>
        RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = TimeSpan.FromSeconds(seconds) });
}
