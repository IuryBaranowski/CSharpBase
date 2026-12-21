using System.Linq.Expressions;
using Domain.Data.Models;
using Domain.Entities;
using Domain.SearchParameter;

namespace Domain.Services;

public interface IBaseService<TEntity> where TEntity : BaseEntity
{
    Task<TEntity> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<TEntity>> GetAllAsync(CancellationToken ct = default);
    Task<PagedResult<TEntity>> GetPagedAsync(BaseSearchParameter search,
        Expression<Func<TEntity, bool>>? filter = null, CancellationToken ct = default);
    Task<PagedResult<T>> GetPagedAsync<T>(BaseSearchParameter search, Expression<Func<TEntity, T>> select,
        Expression<Func<TEntity, bool>>? filter = null, CancellationToken ct = default);
    Task<TEntity> InsertAsync(TEntity entity, CancellationToken ct = default);
    Task<List<TEntity>> InsertRangeAsync(IEnumerable<TEntity> entities, CancellationToken ct = default);
    Task<TEntity> UpdateAsync(TEntity entity, CancellationToken ct = default);
    Task<List<TEntity>> UpdateRangeAsync(IEnumerable<TEntity> entities, CancellationToken ct = default);
    Task<TEntity> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<List<TEntity>> DeleteRangeAsync(IEnumerable<Guid> ids, CancellationToken ct = default);
    Task<TEntity> UpdatePartialAsync(Guid id, Action<TEntity> update, CancellationToken ct = default);
}
