using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IoC;

public static class NativeInjector
{
    public static void AddApplication(this IServiceCollection services, IConfiguration config)
    {
        services.AddRepositories(config);
        services.AddDomainServices();
    }
}
