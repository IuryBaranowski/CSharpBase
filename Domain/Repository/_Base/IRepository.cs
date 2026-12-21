using Domain.Data.Models;
using Domain.Entities;
using System.Linq.Expressions;

namespace Domain.Repository;

public interface IRepository<TEntity, TKey> where TEntity : class, IEntity<TKey> where TKey : notnull
{
    // Reads are detached except for FindAsync, used for tracked edits.
    Task<TEntity?> FindAsync(TKey id, CancellationToken ct = default);
    Task<TEntity?> GetAsync(TKey id, CancellationToken ct = default);
    Task<List<TEntity>> GetByIdsAsync(IEnumerable<TKey> ids, CancellationToken ct = default);
    Task<List<TEntity>> GetAllAsync(Expression<Func<TEntity, bool>>? filter = null, CancellationToken ct = default);
    IQueryable<TEntity> Query(Expression<Func<TEntity, bool>>? filter = null);
    IQueryable<TEntity> QueryDeleted(Expression<Func<TEntity, bool>>? filter = null);
    Task<bool> ExistsAsync(Expression<Func<TEntity, bool>> filter, CancellationToken ct = default);
    Task<int> CountAsync(Expression<Func<TEntity, bool>>? filter = null, CancellationToken ct = default);
    Task<T> MaxAsync<T>(Expression<Func<TEntity, T>> selector, Expression<Func<TEntity, bool>>? filter = null, CancellationToken ct = default);
    Task<T> MinAsync<T>(Expression<Func<TEntity, T>> selector, Expression<Func<TEntity, bool>>? filter = null, CancellationToken ct = default);

    Task<PagedResult<TEntity>> GetPagedAsync(int page, int pageSize,
        Expression<Func<TEntity, bool>>? filter = null,
        Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>? orderBy = null, CancellationToken ct = default);
    Task<PagedResult<T>> GetPagedAsync<T>(int page, int pageSize, Expression<Func<TEntity, T>> select,
        Expression<Func<TEntity, bool>>? filter = null,
        Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>? orderBy = null, CancellationToken ct = default);

    // Stage changes for a shared SaveChangesAsync. Remove schedules a soft delete.
    void Add(TEntity entity);
    void Remove(TEntity entity);
    Task<int> SaveChangesAsync(CancellationToken ct = default, string? actorId = null);

    // These operations save immediately, rejecting unrelated pending changes.
    Task<TEntity> InsertAsync(TEntity entity, string? actorId = null, CancellationToken ct = default);
    Task<List<TEntity>> InsertRangeAsync(IEnumerable<TEntity> entities, string? actorId = null, CancellationToken ct = default);
    Task<TEntity> UpdateAsync(TEntity entity, string? actorId = null, CancellationToken ct = default);
    Task<TEntity> UpdatePartialAsync(TKey id, Action<TEntity> update, string? actorId = null, CancellationToken ct = default);
    Task<List<TEntity>> UpdateRangeAsync(IEnumerable<TEntity> entities, string? actorId = null, CancellationToken ct = default);
    Task<TEntity> DeleteAsync(TKey id, string? actorId = null, CancellationToken ct = default);
    Task<List<TEntity>> DeleteRangeAsync(IEnumerable<TKey> ids, string? actorId = null, CancellationToken ct = default);
    Task<TEntity> HardDeleteAsync(TKey id, CancellationToken ct = default);
    Task<List<TEntity>> HardDeleteRangeAsync(IEnumerable<TKey> ids, CancellationToken ct = default);

    Task<int> ExecuteUpdateAsync<TValue>(Expression<Func<TEntity, bool>> filter,
        Expression<Func<TEntity, TValue>> property, TValue value, string? actorId = null, CancellationToken ct = default);
    Task<int> ExecuteSoftDeleteAsync(Expression<Func<TEntity, bool>> filter, string? actorId = null, CancellationToken ct = default);
    Task<int> ExecuteDeleteAsync(Expression<Func<TEntity, bool>> filter, CancellationToken ct = default);
}
