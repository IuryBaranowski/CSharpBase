#:property PublishAot=false
#:project ../Repository/Repository.csproj
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Repository;

// This check only accepts a dedicated loopback test database. Never use application settings.
var connection = Environment.GetEnvironmentVariable("TEST_POSTGRES") ?? throw new Exception("Set TEST_POSTGRES.");
var settings = new NpgsqlConnectionStringBuilder(connection);
if (settings.Database != "csharp_base_ci" || settings.Host is not ("localhost" or "127.0.0.1"))
    throw new InvalidOperationException("Use only the disposable csharp_base_ci database on localhost.");

var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options;
await using var db = new AppDbContext(options);
await db.Database.MigrateAsync();
await using var second = new AppDbContext(options);
var firstRepo = new UserRepository(db);
var secondRepo = new UserRepository(second);
var name = Guid.NewGuid().ToString("N");
var user = await firstRepo.InsertAsync(new User { UserName = name, PasswordHash = "fixture" });
try
{
    var stale = await secondRepo.GetAsync(user.Id) ?? throw new Exception("Failed to read the record.");
    await firstRepo.UpdatePartialAsync(user.Id, u => u.PasswordHash = "updated");
    stale.PasswordHash = "stale";
    try
    {
        await secondRepo.UpdateAsync(stale);
        throw new Exception("The database accepted a stale update.");
    }
    catch (DbUpdateConcurrencyException) { Console.WriteLine("OK xmin"); }

    db.ChangeTracker.Clear();
    if (await firstRepo.ExecuteSoftDeleteAsync(x => x.Id == user.Id) != 1 ||
        await firstRepo.ExistsAsync(x => x.Id == user.Id)) throw new Exception("Soft delete failed.");
    Console.WriteLine("OK PostgreSQL");
}
finally
{
    db.ChangeTracker.Clear();
    await firstRepo.ExecuteDeleteAsync(x => x.Id == user.Id);
}
