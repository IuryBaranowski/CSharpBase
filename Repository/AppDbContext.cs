using Domain.Interfaces;
using Repository.Configurations;
using System.Linq.Expressions;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Repository;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser? currentUser = null) : DbContext(options)
{
    internal const string SoftDeleteFilter = "SoftDelete";

    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Apply the named filter once per mapped hierarchy, including future entities.
        foreach (var type in modelBuilder.Model.GetEntityTypes().ToArray())
        {
            if (type.BaseType != null || !typeof(IAuditableEntity).IsAssignableFrom(type.ClrType))
                continue;

            var entity = modelBuilder.Entity(type.ClrType);
            if (typeof(BaseEntity).IsAssignableFrom(type.ClrType))
            {
                if (Database.IsNpgsql())
                    entity.Property<uint>(nameof(BaseEntity.Version)).IsRowVersion();
                else
                    entity.Ignore(nameof(BaseEntity.Version));
            }

            var row = Expression.Parameter(type.ClrType, "row");
            var deletedAt = Expression.Property(row, nameof(IAuditableEntity.DeletedAt));
            var active = Expression.Equal(deletedAt, Expression.Constant(null, typeof(DateTimeOffset?)));
            entity.HasQueryFilter(SoftDeleteFilter, Expression.Lambda(active, row));
            entity.Property(nameof(IAuditableEntity.DeletedAt)).IsConcurrencyToken();
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyAudit(null);
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyAudit(null);
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    internal Task<int> SaveAsAsync(string? actorId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        ApplyAudit(actorId);
        return base.SaveChangesAsync(true, ct);
    }

    internal string ResolveActor(string? actorId) =>
        string.IsNullOrWhiteSpace(actorId) ? currentUser?.Id?.ToString() ?? "system" : actorId;

    private void ApplyAudit(string? actorId)
    {
        var actor = ResolveActor(actorId);
        var now = DateTimeOffset.UtcNow;

        foreach (var entry in ChangeTracker.Entries<IAuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Property(x => x.CreatedAt).CurrentValue = now;
                entry.Property(x => x.CreatedBy).CurrentValue = actor;
                entry.Property(x => x.DeletedAt).CurrentValue = null;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Property(x => x.CreatedAt).IsModified = false;
                entry.Property(x => x.CreatedBy).IsModified = false;
                if (entry.Property(x => x.DeletedAt).OriginalValue != null)
                    throw new InvalidOperationException("Cannot update a deleted record.");
                if (entry.Entity.DeletedAt != null)
                    entry.Property(x => x.DeletedAt).CurrentValue = now;
            }
            else continue;

            entry.Property(x => x.UpdatedAt).CurrentValue = now;
            entry.Property(x => x.UpdatedBy).CurrentValue = actor;
        }
    }
}
