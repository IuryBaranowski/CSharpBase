using System.Linq.Expressions;
using Domain.Data.Models;
using Domain.Entities;
using Domain.SearchParameter;
using Domain.Exceptions;
using Domain.Repository;

namespace Domain.Services;

public abstract class BaseService<TEntity, TRepository>(TRepository repository) : IBaseService<TEntity>
    where TEntity : BaseEntity
    where TRepository : IRepository<TEntity, Guid>
{
    protected TRepository Repository { get; } = repository;

    public async Task<TEntity> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await Repository.GetAsync(id, ct) ?? throw new NotFoundException("Record not found.");

    public Task<List<TEntity>> GetAllAsync(CancellationToken ct = default) =>
        Repository.GetAllAsync(ct: ct);

    public Task<PagedResult<TEntity>> GetPagedAsync(BaseSearchParameter search,
        Expression<Func<TEntity, bool>>? filter = null, CancellationToken ct = default) =>
        GetPagedAsync(search, row => row, filter, ct);

    public Task<PagedResult<T>> GetPagedAsync<T>(BaseSearchParameter search, Expression<Func<TEntity, T>> select,
        Expression<Func<TEntity, bool>>? filter = null, CancellationToken ct = default)
    {
        search.Validate();
        return Repository.GetPagedAsync(search.Page, search.PageSize, select, filter,
            query => Order(query, search.OrderBy, search.IsDesc), ct);
    }

    protected virtual IOrderedQueryable<TEntity> Order(IQueryable<TEntity> query, string field, bool descending) =>
        field.ToLowerInvariant() switch
        {
            "id" => descending ? query.OrderByDescending(x => x.Id) : query.OrderBy(x => x.Id),
            "createdat" => descending ? query.OrderByDescending(x => x.CreatedAt) : query.OrderBy(x => x.CreatedAt),
            "updatedat" => descending ? query.OrderByDescending(x => x.UpdatedAt) : query.OrderBy(x => x.UpdatedAt),
            "createdby" => descending ? query.OrderByDescending(x => x.CreatedBy) : query.OrderBy(x => x.CreatedBy),
            "updatedby" => descending ? query.OrderByDescending(x => x.UpdatedBy) : query.OrderBy(x => x.UpdatedBy),
            _ => throw new RequestValidationException("Invalid sort field.")
        };

    public Task<TEntity> InsertAsync(TEntity entity, CancellationToken ct = default) =>
        Repository.InsertAsync(entity, ct: ct);

    public Task<List<TEntity>> InsertRangeAsync(IEnumerable<TEntity> entities, CancellationToken ct = default) =>
        Repository.InsertRangeAsync(entities, ct: ct);

    public Task<TEntity> UpdateAsync(TEntity entity, CancellationToken ct = default) =>
        Repository.UpdateAsync(entity, ct: ct);

    public Task<List<TEntity>> UpdateRangeAsync(IEnumerable<TEntity> entities, CancellationToken ct = default) =>
        Repository.UpdateRangeAsync(entities, ct: ct);

    public Task<TEntity> DeleteAsync(Guid id, CancellationToken ct = default) =>
        Repository.DeleteAsync(id, ct: ct);

    public Task<List<TEntity>> DeleteRangeAsync(IEnumerable<Guid> ids, CancellationToken ct = default) =>
        Repository.DeleteRangeAsync(ids, ct: ct);

    public Task<TEntity> UpdatePartialAsync(Guid id, Action<TEntity> update, CancellationToken ct = default) =>
        Repository.UpdatePartialAsync(id, update, ct: ct);
}
