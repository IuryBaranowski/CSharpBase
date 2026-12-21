using Domain.Data.Models;
namespace Repository;

using System.Linq.Expressions;
using Domain.Entities;
using Domain.Repository;
using Microsoft.EntityFrameworkCore;

public class BaseRepository<TEntity, TKey>(AppDbContext context) : IRepository<TEntity, TKey>
    where TEntity : class, IEntity<TKey> where TKey : notnull
{
    protected DbSet<TEntity> Entities => context.Set<TEntity>();
    protected IQueryable<TEntity> IncludingDeleted => Entities.IgnoreQueryFilters([AppDbContext.SoftDeleteFilter]);

    public IQueryable<TEntity> Query(Expression<Func<TEntity, bool>>? filter = null) =>
        Filter(Entities.AsNoTracking(), filter);

    public IQueryable<TEntity> QueryDeleted(Expression<Func<TEntity, bool>>? filter = null) =>
        Filter(IncludingDeleted.AsNoTracking().Where(x => x.DeletedAt != null), filter);

    private static IQueryable<TEntity> Filter(IQueryable<TEntity> query, Expression<Func<TEntity, bool>>? filter) =>
        filter == null ? query : query.Where(filter);

    public Task<TEntity?> GetAsync(TKey id, CancellationToken ct = default) =>
        Query().SingleOrDefaultAsync(x => x.Id.Equals(id), ct);

    public async Task<TEntity?> FindAsync(TKey id, CancellationToken ct = default)
    {
        var entity = await Entities.FindAsync([id], ct);
        return entity?.DeletedAt == null ? entity : null;
    }

    public Task<List<TEntity>> GetByIdsAsync(IEnumerable<TKey> ids, CancellationToken ct = default) =>
        LoadAsync(Query(), ids, ct);

    private static Task<List<TEntity>> LoadAsync(IQueryable<TEntity> query, IEnumerable<TKey> ids, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var keys = ids as TKey[] ?? ids.ToArray();
        return keys.Length == 0 ? Task.FromResult(new List<TEntity>()) :
            query.Where(x => keys.Contains(x.Id)).ToListAsync(ct);
    }

    public Task<List<TEntity>> GetAllAsync(Expression<Func<TEntity, bool>>? filter = null, CancellationToken ct = default) =>
        Query(filter).ToListAsync(ct);

    public Task<bool> ExistsAsync(Expression<Func<TEntity, bool>> filter, CancellationToken ct = default) =>
        Query(filter).AnyAsync(ct);

    public Task<int> CountAsync(Expression<Func<TEntity, bool>>? filter = null, CancellationToken ct = default) =>
        Query(filter).CountAsync(ct);

    public Task<T> MaxAsync<T>(Expression<Func<TEntity, T>> selector, Expression<Func<TEntity, bool>>? filter = null,
        CancellationToken ct = default) => Query(filter).MaxAsync(selector, ct);

    public Task<T> MinAsync<T>(Expression<Func<TEntity, T>> selector, Expression<Func<TEntity, bool>>? filter = null,
        CancellationToken ct = default) => Query(filter).MinAsync(selector, ct);

    public Task<PagedResult<TEntity>> GetPagedAsync(int page, int pageSize,
        Expression<Func<TEntity, bool>>? filter = null,
        Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>? orderBy = null, CancellationToken ct = default) =>
        GetPagedAsync(page, pageSize, x => x, filter, orderBy, ct);

    public async Task<PagedResult<T>> GetPagedAsync<T>(int page, int pageSize, Expression<Func<TEntity, T>> select,
        Expression<Func<TEntity, bool>>? filter = null,
        Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>? orderBy = null, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(page);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
        var offset = (long)(page - 1) * pageSize;
        var query = Query(filter);
        var sorted = orderBy == null ? query.OrderBy(x => x.Id) : orderBy(query).ThenBy(x => x.Id);
        var count = await query.CountAsync(ct);
        if (offset >= count) return new([], count, page, pageSize);

        var rows = await sorted.Skip((int)offset).Take(pageSize).Select(select).ToListAsync(ct);
        return new(rows, count, page, pageSize);
    }

    public void Add(TEntity entity) => Entities.Add(entity);

    public void Remove(TEntity entity)
    {
        var entry = context.Entry(entity);
        if (entry.State == EntityState.Detached)
        {
            var tracked = Entities.Local.FindEntry(entity.Id);
            if (tracked != null) entry = tracked;
            else entry.State = EntityState.Unchanged;
        }
        if (entry.State == EntityState.Added)
            entry.State = EntityState.Detached;
        else if (entry.Entity.DeletedAt == null)
            entry.Property(x => x.DeletedAt).CurrentValue = DateTimeOffset.UtcNow;
    }

    public Task<int> SaveChangesAsync(CancellationToken ct = default, string? actorId = null) =>
        context.SaveAsAsync(actorId, ct);

    public async Task<TEntity> InsertAsync(TEntity entity, string? actorId = null, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        EnsureNoPendingChanges();
        Add(entity);
        await SaveChangesAsync(ct, actorId);
        return entity;
    }

    public async Task<List<TEntity>> InsertRangeAsync(IEnumerable<TEntity> entities, string? actorId = null,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var rows = entities.ToList();
        if (rows.Count == 0) return rows;
        EnsureNoPendingChanges();
        Entities.AddRange(rows);
        await SaveChangesAsync(ct, actorId);
        return rows;
    }

    public Task<TEntity> UpdateAsync(TEntity entity, string? actorId = null, CancellationToken ct = default) =>
        UpdatePartialAsync(entity.Id, row =>
        {
            CheckVersion(entity, row);
            CopyValues(entity, row);
        }, actorId, ct);

    private static void CheckVersion(TEntity source, TEntity target)
    {
        if (source is BaseEntity detached && target is BaseEntity existing && detached.Version != existing.Version)
            throw new DbUpdateConcurrencyException("The record has changed. Reload it before saving.");
    }

    private void CopyValues(TEntity source, TEntity target)
    {
        var entry = context.Entry(target);
        foreach (var property in entry.Properties)
        {
            var field = property.Metadata;
            if (field.IsPrimaryKey() || field.IsConcurrencyToken || field.IsShadowProperty() ||
                field.Name is nameof(IAuditableEntity.CreatedAt) or nameof(IAuditableEntity.CreatedBy) or
                    nameof(IAuditableEntity.UpdatedAt) or nameof(IAuditableEntity.UpdatedBy) or nameof(IAuditableEntity.DeletedAt)) continue;
            property.CurrentValue = field.GetGetter().GetClrValueUsingContainingEntity(source);
        }
    }

    public async Task<TEntity> UpdatePartialAsync(TKey id, Action<TEntity> update, string? actorId = null,
        CancellationToken ct = default)
    {
        var row = await FindAsync(id, ct) ?? throw Missing(id);
        EnsureNoPendingChanges(row);
        update(row);
        await SaveChangesAsync(ct, actorId);
        return row;
    }

    public async Task<List<TEntity>> UpdateRangeAsync(IEnumerable<TEntity> entities, string? actorId = null,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var byId = entities.ToDictionary(x => x.Id);
        var allowed = byId.Values.ToHashSet(ReferenceEqualityComparer.Instance);
        EnsureNoPendingChanges(allowed: allowed);
        var rows = await LoadAsync(Entities, byId.Keys, ct);
        foreach (var row in rows) CheckVersion(byId[row.Id], row);
        foreach (var row in rows) CopyValues(byId[row.Id], row);
        if (rows.Count > 0) await SaveChangesAsync(ct, actorId);
        return rows;
    }

    public async Task<TEntity> DeleteAsync(TKey id, string? actorId = null, CancellationToken ct = default)
    {
        var row = await FindAsync(id, ct) ?? throw Missing(id);
        EnsureNoPendingChanges(row);
        Remove(row);
        await SaveChangesAsync(ct, actorId);
        return row;
    }

    public async Task<List<TEntity>> DeleteRangeAsync(IEnumerable<TKey> ids, string? actorId = null,
        CancellationToken ct = default)
    {
        EnsureNoPendingChanges();
        var rows = await LoadAsync(Entities, ids, ct);
        foreach (var row in rows) Remove(row);
        if (rows.Count > 0) await SaveChangesAsync(ct, actorId);
        return rows;
    }

    public async Task<TEntity> HardDeleteAsync(TKey id, CancellationToken ct = default) =>
        (await HardDeleteRangeAsync([id], ct)).SingleOrDefault() ?? throw Missing(id);

    public async Task<List<TEntity>> HardDeleteRangeAsync(IEnumerable<TKey> ids, CancellationToken ct = default)
    {
        EnsureNoPendingChanges();
        var rows = await LoadAsync(IncludingDeleted, ids, ct);
        if (rows.Count == 0) return rows;
        Entities.RemoveRange(rows);
        await SaveChangesAsync(ct);
        return rows;
    }

    public Task<int> ExecuteUpdateAsync<TValue>(Expression<Func<TEntity, bool>> filter,
        Expression<Func<TEntity, TValue>> property, TValue value,
        string? actorId = null, CancellationToken ct = default)
    {
        if (property.Body is not MemberExpression { Expression: ParameterExpression } member ||
            Entities.EntityType.FindProperty(member.Member.Name) is not { } field ||
            field.IsPrimaryKey() || field.IsConcurrencyToken || field.ValueGenerated != Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never ||
            typeof(IAuditableEntity).GetProperty(field.Name) != null)
            throw new ArgumentException("Select an editable scalar property.", nameof(property));

        var now = DateTimeOffset.UtcNow;
        var actor = context.ResolveActor(actorId);
        return DirectQuery(filter).ExecuteUpdateAsync(set => set
            .SetProperty(property, value)
            .SetProperty(x => x.UpdatedAt, now)
            .SetProperty(x => x.UpdatedBy, actor), ct);
    }

    public Task<int> ExecuteSoftDeleteAsync(Expression<Func<TEntity, bool>> filter,
        string? actorId = null, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var actor = context.ResolveActor(actorId);
        return DirectQuery(filter).ExecuteUpdateAsync(set => set
            .SetProperty(x => x.DeletedAt, (DateTimeOffset?)now)
            .SetProperty(x => x.UpdatedAt, now)
            .SetProperty(x => x.UpdatedBy, actor), ct);
    }

    public Task<int> ExecuteDeleteAsync(Expression<Func<TEntity, bool>> filter, CancellationToken ct = default) =>
        DirectQuery(filter, includeDeleted: true).ExecuteDeleteAsync(ct);

    private IQueryable<TEntity> DirectQuery(Expression<Func<TEntity, bool>> filter, bool includeDeleted = false)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (context.ChangeTracker.Entries<TEntity>().Any())
            throw new InvalidOperationException("Direct operations require a scope with no tracked entities of this type.");
        return (includeDeleted ? IncludingDeleted : Entities).Where(filter);
    }

    private void EnsureNoPendingChanges(TEntity? current = null, HashSet<object?>? allowed = null)
    {
        if (context.ChangeTracker.Entries().Any(e => !ReferenceEquals(e.Entity, current) && allowed?.Contains(e.Entity) != true &&
            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Save pending changes before performing an immediate write.");
    }

    private static KeyNotFoundException Missing(TKey id) => new($"{typeof(TEntity).Name} ({id}) not found.");
}
