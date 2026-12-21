using Domain.Services;
using Microsoft.Extensions.DependencyInjection;

namespace IoC;

internal static class ServiceInitializer
{
    internal static void AddDomainServices(this IServiceCollection services) =>
        services.AddScoped<IUserService, UserService>();
}
