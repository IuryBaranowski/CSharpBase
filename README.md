# CSharpBase

A .NET 11 API template with PostgreSQL, EF Core and local JWT authentication. The solution starts with one entity, `User`, and four projects.

| Project | Responsibility |
|---|---|
| Api | Controllers, DTOs, FluentValidation, JWT, middleware and OpenAPI documentation |
| Domain | Entities, services, repository interfaces and transaction contracts |
| IoC | Service registration, persistence and connection settings |
| Repository | DbContext, mappings, migrations and PostgreSQL operations |

The API calls services through interfaces. IoC connects those interfaces to their implementations for each request. The domain has no dependency on the API or Entity Framework.

## Create a new solution

Install the template once from the original repository root. Generate new solutions outside that folder.

```powershell
dotnet new install .
Set-Location ..
dotnet new csharp-base -n MyApi
Set-Location MyApi
```

The template uses your solution name in Swagger, the Dockerfile and JWT settings. It generates a unique secrets ID and keeps the four project names. Generated solutions exclude the template installer and local settings.

## Run locally

Install the .NET 11 SDK and PowerShell 7.1 or later. Use a dedicated PostgreSQL database or follow the Docker instructions below. Run these commands from the solution root.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DOTNET_ENVIRONMENT = 'Development'
./scripts/setup.ps1
./scripts/update-database.ps1
dotnet run --project Api -- --urls http://localhost:5050
```

Setup restores the local dotnet-ef tool and creates a unique `Local.Secrets.props` for this copy. It prompts for a missing connection string and generates a random JWT key if needed. A typical connection string looks like `Host=localhost;Port=5432;Database=app;Username=app;Password=your-password`. Check the target database before confirming migrations.

The local ID overrides the default ID derived from the solution path. When upgrading an earlier copy, the original secrets remain in their previous store. Configure them again during setup. Keep `Local.Secrets.props` on your machine and out of version control.

For subsequent runs, set both environment variables and run the last command. Use User Secrets only in development. In other environments, supply `ConnectionStrings__Default`, `Jwt__Key` (at least 32 random bytes encoded in Base64), `Jwt__Issuer` and `Jwt__Audience` through external configuration. Apply migrations explicitly and configure HTTPS before exposing the API.

## Run with Docker

```powershell
./scripts/setup.ps1 -Docker
docker compose up -d --build
```

Setup creates a local `.env` file and refuses to overwrite an existing one. Compose starts PostgreSQL 17 on the project network, runs the migration bundle through the migrate service and starts the API in Development at http://localhost:5050. The API runs as a non-root user. PostgreSQL has no published host port.

Stop the environment with `docker compose down`. The pgdata volume persists. Keep the same .env file while reusing it.

## Endpoints

| Method and path | Access | Result |
|---|---|---|
| POST /auth/login | Public | JWT and UTC expiration time, or 401 for invalid credentials |
| GET /health/live | Public | 200 when the process responds |
| GET /health and /health/ready | Public | 200 when the database is reachable, otherwise 503 |
| GET /swagger | Development | Interactive API documentation |

The template creates no default accounts. Once your application has a user, submit their credentials in [Swagger](http://localhost:5050/swagger). Paste only the accessToken value into **Authorize**. Login returns a token response. JSON serialization excludes PasswordHash. Soft deletion blocks new logins. Previously issued tokens can remain valid until expiration.

## Verification and CI

```powershell
./scripts/verify.ps1
```

The script restores tools and packages, builds in Release mode, checks formatting and pending model changes, and runs `checks/Smoke.cs`. The checks use in-memory SQLite and a temporary local HTTP server. They require no local JWT or database settings. Run them separately with `dotnet run --file checks/Smoke.cs`.

To include PostgreSQL, point TEST_POSTGRES exclusively at a disposable database named csharp_base_ci on localhost or 127.0.0.1. Run `./scripts/verify.ps1 -Postgres`. This check applies migrations, verifies concurrency and soft deletion, and removes its test record. Both check files run directly through the SDK without adding projects.

The workflow in .github/workflows/ci.yml runs on pushes and pull requests. It uses a disposable PostgreSQL service, validates Compose and builds the Docker image. It does not publish images or deploy the API.

Directory.Packages.props centralizes project package versions. Directory.Build.props defines build and audit settings. The global.json file selects a stable 11.0 SDK.

## Extend the application

1. Define the entity and its contract in Domain. Implement its service in Domain/Services.
2. Derive the mapping from BaseEntityConfiguration in Repository/Configurations. The context registers mappings automatically. Inject `IRepository<TEntity, Guid>` for standard operations or extend BaseRepository for custom queries, as UserRepository does.
3. Register services in IoC/ServiceInitializer.cs and repositories in IoC/RepositoryInitializer.cs. Controllers require JWT authentication by default. Use [AllowAnonymous] only for public routes.
4. Create a migration with `./scripts/create-migration.ps1 -Name MyChange`. Review it before applying it. The equivalent EF Core commands are below.

```powershell
dotnet ef migrations add MyChange --project Repository --startup-project Api
dotnet ef database update --project Repository --startup-project Api
```

## Repository usage

Entities live in Domain/Data/Entities. BaseEntity provides a Guid ID, Version, CreatedBy, UpdatedBy, CreatedAt, UpdatedAt and DeletedAt. The generic repository supports other key types through `IEntity<TKey>`. This example assumes an IUserRepository named users and a CancellationToken named ct.

```csharp
var page = await users.GetPagedAsync(
    page: 1, pageSize: 20,
    select: u => new { u.Id, u.UserName },
    filter: u => u.UserName.StartsWith("A"),
    orderBy: q => q.OrderByDescending(u => u.CreatedAt),
    ct: ct);

var total = await users.CountAsync(ct: ct);
var lastChange = await users.MaxAsync(u => (DateTimeOffset?)u.UpdatedAt, ct: ct);
var removed = users.QueryDeleted(u => u.UpdatedBy == "admin");
```

- GetAsync, GetByIdsAsync, GetAllAsync and Query return untracked results. FindAsync tracks the entity for editing. Compose LINQ with Query or QueryDeleted within the current scope.
- GetPagedAsync returns Rows, RowCount, Page, PageSize and PageCount. Pages start at 1. Omit select to retrieve entities. Id breaks sorting ties. Project only public fields into API responses.
- CountAsync, ExistsAsync, MinAsync and MaxAsync consider active records. Use a nullable selector for minimum or maximum over a potentially empty set.
- InsertAsync, UpdateAsync, UpdatePartialAsync and DeleteAsync save immediately. Supply all editable scalar fields for full updates. For grouped changes, use Add, FindAsync or Remove followed by SaveChangesAsync. Explicit saves persist all pending context changes. Immediate writes reject unrelated pending changes.
- InsertRangeAsync and UpdateRangeAsync take entities. DeleteRangeAsync and HardDeleteRangeAsync take IDs. Each batch returns the affected entities and uses at most one save. Batch updates require unique IDs. Batches skip missing records. Individual changes to missing records throw KeyNotFoundException.
- Remove and DeleteAsync perform soft deletion. Deleted usernames stay reserved. HardDeleteAsync and HardDeleteRangeAsync permanently remove matching records, including previously deleted ones.
- Audit fields use the explicit actorId first, then the JWT user ID, then system. Never take actorId directly from a form. The context records UTC timestamps, preserves creation details and stores the deleting user in UpdatedBy. AddEntityAudit marks older records with the migration timestamp and the actor migration.

### Concurrency and direct operations

PostgreSQL maps Version to xmin. Preserve the original version when constructing detached objects for UpdateAsync or UpdateRangeAsync. Version conflicts produce HTTP 409. The concurrency migration records the mapping without creating a system column. Partial updates by ID load the current version on the server.

Direct operations execute SQL immediately and return the affected row count. Use a scope without tracked entities of that type. Include the expected version in the filter when concurrency checks are necessary.

- ExecuteUpdateAsync takes a filter, an editable scalar property and a value. It protects keys and sets audit fields.
- ExecuteSoftDeleteAsync marks active records as deleted and updates the actor and timestamp.
- ExecuteDeleteAsync permanently removes all matches, including soft-deleted records.

## Services and search

Use `BaseService<TEntity, TRepository>` for Guid-based entities. Expose a focused service contract like IUserService or extend IBaseService when all its operations apply. The base service supports reads, individual and batch writes, partial updates and soft deletion. Permanent deletion requires explicit repository access.

BaseSearchParameter defaults to page 1 with 20 records. The page size ranges from 1 to 100. OrderBy accepts Id, CreatedAt, UpdatedAt, CreatedBy and UpdatedBy. Set IsDesc to reverse the order. Override Order in the service to allow additional fields.

```csharp
var search = new BaseSearchParameter { Page = 1, PageSize = 10, OrderBy = "CreatedAt", IsDesc = true };
var result = await GetPagedAsync(search, select: u => new { u.Id, u.UserName }, ct: ct);
```

## Transactions

Inject IUnitOfWork and the repositories into the same scope. Start the transaction before making changes. This example assumes the service has prepared two entities.

```csharp
await using var tx = await unitOfWork.BeginTransactionAsync(ct);
await repository.InsertAsync(first, ct: ct);
repository.Add(second);
await tx.CommitAsync(ct);
```

CommitAsync saves pending changes and commits the transaction. RollbackAsync or disposal without a commit rolls back writes and clears the entire context's change tracker. Reload entities after rollback. For a single ordinary write, SaveChangesAsync is sufficient.

## Controllers, validation and errors

- Inherit from BaseController to access CurrentUser and CorrelationId. ICurrentUser reads the sub, name and role claims. The local issuer supplies sub and name. The template has no role management.
- Keep requests and responses in Api/DTO. PublicBaseDto exposes the ID. Use PrivateBaseDto when callers may see audit fields and the version. Enforce authorization separately.
- Derive validators from `BaseValidator<T>` in Api/Validators. Register `IValidator<T>` in ServiceCollectionExtensions and call ValidateAsync with a cancellation token as shown in AuthController. Keep domain constraints in services.
- ApiExceptionHandler returns Problem Details for invalid requests (400), invalid credentials (401), forbidden access (403), missing records (404), conflicts (409), business rules (422), internal errors (500) and timeouts (504). Use client-safe messages in domain exceptions. HTTP errors include code and correlationId.
- Request logs include method, route template, status, duration, user ID and correlation ID. The request middleware omits bodies, passwords, tokens and query strings. Internal error logs include exception types and stack traces. Keep sensitive EF logging disabled in production.

## HTTP settings

| Key | Default | Purpose |
|---|---|---|
| Jwt:LifetimeMinutes | 30 | Token lifetime in minutes |
| Cors:AllowedOrigins | [] | No external origins by default. Use a list such as `["https://app.example.com"]` without trailing slashes |
| RateLimit:GlobalPermitLimit | 120 | Requests per IP per window, including login |
| RateLimit:LoginPermitLimit | 10 | Additional login limit per IP |
| RateLimit:WindowSeconds | 60 | Fixed window in seconds. Excess requests receive 429 |
| CorrelationId:HeaderName | X-Correlation-ID | Request and response correlation header |
| Compression:EnableForHttps | false | Brotli and Gzip over HTTP. Review responses containing secrets or reflected input before enabling HTTPS compression |

Counters are local to each instance. Restart the API after changing settings. The server validates JWT options at startup.

## PostgreSQL and reverse proxies

Postgres:Timeout and Postgres:CommandTimeout use seconds. Postgres:MaxPoolSize limits the pool. Explicit connection string values take precedence. Postgres:OpenRetries allows 0 to 4 additional asynchronous connection attempts for transient failures. The interceptor never retries SQL commands or transactions.

Proxy:TrustedProxies defaults to an empty list. Supply exact IP addresses for trusted reverse proxies. The API processes one hop of X-Forwarded-For and X-Forwarded-Proto and uses the resulting address for per-IP limits. The proxy must control these headers.
