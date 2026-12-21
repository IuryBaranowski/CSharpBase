using Domain.Interfaces;
using Domain.Repository;

namespace Repository.Transactions;

public sealed class UnitOfWork(AppDbContext context) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken ct = default) => context.SaveChangesAsync(ct);

    public async Task<IRepositoryTransaction> BeginTransactionAsync(CancellationToken ct = default)
    {
        var transaction = await context.Database.BeginTransactionAsync(ct);
        return new RepositoryTransaction(context, transaction);
    }
}
