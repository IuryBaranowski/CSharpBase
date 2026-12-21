#:property PublishAot=false
#:property ManagePackageVersionsCentrally=false
#:project ../Api/Api.csproj
#:package Microsoft.EntityFrameworkCore.Sqlite@11.0.1
using System.Text.Json;
using Api.Extensions;
using Api.Controllers;
using Api.DTO.Auth;
using Domain.Entities;
using Domain.Services;
using Domain.Interfaces;
using Domain.Repository;
using Domain.SearchParameter;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Repository;
using IoC;

void Check(bool condition, string label) { if (!condition) throw new Exception(label); Console.WriteLine("OK " + label); }
using var conn = new SqliteConnection("Data Source=:memory:");
conn.Open();
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development", ApplicationName = typeof(AuthController).Assembly.GetName().Name, ContentRootPath = Path.GetTempPath() });
builder.Logging.ClearProviders();
builder.WebHost.UseUrls("http://127.0.0.1:0");
builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
{
    ["Jwt:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
    ["Jwt:Audience"] = "test",
    ["Jwt:Issuer"] = "test",
    ["Cors:AllowedOrigins:0"] = "https://frontend.test",
    ["RateLimit:LoginPermitLimit"] = "3",
    ["RateLimit:GlobalPermitLimit"] = "15"
});
builder.Services.AddApplication(builder.Configuration);
builder.Services.AddApi();
builder.Services.AddScoped<AppDbContext>(sp => new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options, sp.GetRequiredService<ICurrentUser>()));
await using var app = builder.Build();
app.ConfigureApplication();
app.MapGet("/identity", async (ICurrentUser user, IUserRepository users) =>
{
    var u = await users.InsertAsync(new User { UserName = "SECOND", PasswordHash = "test" });
    return Results.Ok(new { user.UserName, user.Id, u.CreatedBy });
});
app.MapGet("/fail", (Func<IResult>)(() => throw new ConflictException("Conflict.")));
var pass = Guid.NewGuid().ToString();
using (var scope = app.Services.CreateScope())
{
    var sp = scope.ServiceProvider;
    var scopedDb = sp.GetRequiredService<AppDbContext>(); scopedDb.Database.EnsureCreated();
    var users = sp.GetRequiredService<IUserService>(); var unit = sp.GetRequiredService<IUnitOfWork>();
    var repo = sp.GetRequiredService<IUserRepository>();
    await using (var tx = await unit.BeginTransactionAsync()) { await users.CreateAsync("test", pass, default); await tx.RollbackAsync(); }
    Check(await repo.CountAsync() == 0 && !scopedDb.ChangeTracker.Entries().Any(), "rollback");
    await using (var tx = await unit.BeginTransactionAsync()) { await users.CreateAsync("test", pass, default); }
    Check(await repo.CountAsync() == 0, "automatic rollback");
    await using (var tx = await unit.BeginTransactionAsync()) { await users.CreateAsync("test", pass, default); await tx.CommitAsync(); }
    var service = (IBaseService<User>)users;
    Check((await service.GetPagedAsync(new() { OrderBy = "UpdatedBy" }, select: x => x.UserName)).Rows.Single() == "TEST", "commit and service");
    try { await service.GetPagedAsync(new() { OrderBy = "PasswordHash" }); throw new Exception(); } catch (RequestValidationException) { Console.WriteLine("OK sort whitelist"); }
}
await app.StartAsync();
using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
client.DefaultRequestHeaders.Add("Origin", "https://frontend.test");
var spec = await client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
var paths = spec.GetProperty("paths");
Check(paths.GetProperty("/auth/login").GetProperty("post").GetProperty("summary").GetString() == "Validate local credentials and issue a JWT.", "English OpenAPI summary");
Check(!paths.GetProperty("/auth/login").GetProperty("post").TryGetProperty("security", out var sec) || sec.GetArrayLength() == 0, "public login in OpenAPI");
Check(paths.GetProperty("/identity").GetProperty("get").GetProperty("security").GetArrayLength() > 0, "protected route in OpenAPI");
var health = await client.GetAsync("/health");
Check(health.IsSuccessStatusCode && health.Headers.Contains("Access-Control-Allow-Origin"), "CORS + health");
Check((int)(await client.GetAsync("/identity")).StatusCode == 401, "fallback");
var bad = await client.PostAsJsonAsync("/auth/login", new { });
var errors = await bad.Content.ReadAsStringAsync();
Check(errors.Contains("Invalid request data.") && errors.Contains("Username is required.") && errors.Contains("Password is required."), "English validation errors");

Check((int)bad.StatusCode == 400 && errors.Contains("correlationId") && errors.Contains("Password") && errors.Contains("VALIDATION_ERROR"), "FluentValidation");
var wrong = await client.PostAsJsonAsync("/auth/login", new { userName = "test", password = "bad" });
Check((int)wrong.StatusCode == 401, "invalid login");
Check((await wrong.Content.ReadAsStringAsync()).Contains("Invalid username or password."), "English login error");
var good = await client.PostAsJsonAsync("/auth/login", new { userName = "test", password = pass });
Check(good.IsSuccessStatusCode, "login");
var token = (await good.Content.ReadFromJsonAsync<TokenResponse>())!;
client.DefaultRequestHeaders.Authorization = new("Bearer", token.AccessToken);
var response = await client.GetAsync("/identity");
var info = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
Check(info!["userName"] == "TEST" && info["id"] == info["createdBy"] && info["id"] != "system", "JWT claims and audit");
Check((int)(await client.GetAsync("/fail")).StatusCode == 409, "problem mapping");
Check((int)(await client.PostAsJsonAsync("/auth/login", new { })).StatusCode == 429, "login limiter");
client.DefaultRequestHeaders.Add("Accept-Encoding", "gzip");
var swagger = await client.GetAsync("/swagger/v1/swagger.json");
Check(swagger.IsSuccessStatusCode && swagger.Content.Headers.ContentEncoding.Contains("gzip"), "swagger gzip");
for (int i = 0; i < 16; i++) health = await client.GetAsync("/health");
Check((int)health.StatusCode == 429, "global limiter");
await app.StopAsync();

using var checks = app.Services.CreateScope();
var ctx = checks.ServiceProvider.GetRequiredService<AppDbContext>();
var repo2 = checks.ServiceProvider.GetRequiredService<IUserRepository>();
var active = await repo2.GetAllAsync();
Check(!JsonSerializer.Serialize(active).Contains("PasswordHash"), "password hashes omitted");
Check(await repo2.ExecuteUpdateAsync(u => u.UserName == "SECOND", u => u.UserName, "NEW", "bulk") == 1, "direct update");
Check(await repo2.ExistsAsync(u => u.UserName == "NEW" && u.UpdatedBy == "bulk"), "bulk audit");
Check(await repo2.ExecuteSoftDeleteAsync(u => u.UserName == "NEW", "cleanup") == 1, "direct soft delete");
Check(await repo2.QueryDeleted().AnyAsync(u => u.UpdatedBy == "cleanup") && !await repo2.ExistsAsync(u => u.UserName == "NEW"), "soft filter");
Check(await repo2.ExecuteDeleteAsync(u => u.UserName == "NEW") == 1, "direct hard delete");
repo2.Add(new User { UserName = "PENDING", PasswordHash = "test" });
try { await repo2.InsertAsync(new User { UserName = "OTHER", PasswordHash = "test" }); throw new Exception("pending changes"); }
catch (InvalidOperationException) { Check(await repo2.CountAsync() == 1, "pending changes protected"); }
ctx.ChangeTracker.Clear();
await using var local = new SqliteConnection("Data Source=:memory:");
await local.OpenAsync();
using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(local).Options);
User Make(string name) => new() { UserName = name, PasswordHash = "a" };

db.Database.EnsureCreated();

var r = new UserRepository(db);
var a = await r.InsertAsync(Make("A"), "first");
var created = a.CreatedAt;
var rows = await r.InsertRangeAsync(new[] { "B", "C", "D" }.Select(Make), "batch");
Check(rows.Count == 3 && rows.All(x => x.CreatedBy == "batch" && x.CreatedAt == x.UpdatedAt), "insert");
db.ChangeTracker.Clear();
var copy = (await r.GetAsync(a.Id))!;
Check(!db.ChangeTracker.Entries().Any() && copy.Id == a.Id && (await r.GetByIdsAsync([a.Id, a.Id])).Count == 1, "detached reads");
var updated = await r.UpdateAsync(new User { Id = a.Id, UserName = "AA", PasswordHash = "b" }, "editor");
Check(updated.CreatedAt == created && updated.CreatedBy == "first" && updated.UpdatedBy == "editor" && updated.UserName == "AA", "audit");
await r.UpdatePartialAsync(a.Id, x => x.PasswordHash = "z", "partial");
Check((await r.GetAsync(a.Id))!.PasswordHash == "z", "partial");
var list = await r.GetAllAsync(x => x.UserName != "AA");
foreach (var x in list) x.PasswordHash = "changed";
Check((await r.UpdateRangeAsync(list.Append(Make("missing")), "bulk")).Count == 3 && await r.CountAsync(x => x.UpdatedBy == "bulk") == 3, "range");
var p1 = await r.GetPagedAsync(1, 2, select: x => x.Id, orderBy: q => q.OrderByDescending(x => x.CreatedBy));
var p2 = await r.GetPagedAsync(2, 2, select: x => x.Id, orderBy: q => q.OrderByDescending(x => x.CreatedBy));
Check(p1.PageCount == 2 && p2.RowCount == 4 && p1.Rows.Union(p2.Rows).Count() == 4 && (await r.GetPagedAsync(int.MaxValue, 100)).Rows.Count == 0, "pages");
try { await r.GetPagedAsync(0, 1); throw new Exception(); } catch (ArgumentOutOfRangeException) { }
Check(await r.MaxAsync(x => x.UserName) == "D" && await r.MinAsync(x => x.UserName, x => x.UserName != "AA") == "B", "min max");
var deleted = await r.DeleteAsync(a.Id, "deleter");
Check(deleted.DeletedAt == deleted.UpdatedAt && deleted.UpdatedBy == "deleter" && await r.FindAsync(a.Id) == null && !await r.ExistsAsync(x => x.Id == a.Id), "soft delete");
db.ChangeTracker.Clear();
Check(await r.FindByNameAsync("AA", default) == null && await r.IsNameReservedAsync("AA") && await r.QueryDeleted().CountAsync() == 1, "login + reservation");
Check((await r.DeleteRangeAsync(list.Select(x => x.Id))).Count == 3 && await r.CountAsync() == 0, "soft range");
Check((await r.HardDeleteAsync(a.Id)).Id == a.Id && !await r.IsNameReservedAsync("AA"), "hard delete");
Check((await r.HardDeleteRangeAsync(list.Select(x => x.Id))).Count == 3 && !await r.QueryDeleted().AnyAsync(), "hard range");
r.Add(a = Make("stage")); await r.SaveChangesAsync();
r.Remove((await r.GetAsync(a.Id))!); await r.SaveChangesAsync();
Check(await r.CountAsync() == 0 && (await r.QueryDeleted().SingleAsync()).CreatedBy == "system", "stage");

