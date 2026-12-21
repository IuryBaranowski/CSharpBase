using Domain.Interfaces;
using Domain.Repository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Repository;
using Repository.Transactions;
using Npgsql;

namespace IoC;

internal static class RepositoryInitializer
{
    internal static void AddRepositories(this IServiceCollection services, IConfiguration config)
    {
        var settings = config.GetSection("Postgres");
        var retries = settings.GetValue("OpenRetries", 0);
        if (retries is < 0 or > 4) throw new InvalidOperationException("Postgres:OpenRetries must be between 0 and 4.");
        var connection = new NpgsqlConnectionStringBuilder(config.GetConnectionString("Default") ?? "");
        if (!connection.ShouldSerialize("Timeout")) connection.Timeout = settings.GetValue("Timeout", 15);
        if (!connection.ShouldSerialize("Command Timeout")) connection.CommandTimeout = settings.GetValue("CommandTimeout", 30);
        if (!connection.ShouldSerialize("Maximum Pool Size")) connection.MaxPoolSize = settings.GetValue("MaxPoolSize", 100);
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connection.ConnectionString)
            .AddInterceptors(new ConnectionRetryInterceptor(retries)));
        services.AddScoped(typeof(IRepository<,>), typeof(BaseRepository<,>));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
    }
}
