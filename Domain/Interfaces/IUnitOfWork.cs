using Domain.Repository;

namespace Domain.Interfaces;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task<IRepositoryTransaction> BeginTransactionAsync(CancellationToken ct = default);
}
