using Domain.Repository;
using Microsoft.EntityFrameworkCore.Storage;

namespace Repository.Transactions;

internal sealed class RepositoryTransaction(AppDbContext context, IDbContextTransaction transaction)
    : IRepositoryTransaction
{
    private bool completed;
    private bool disposed;

    public async Task CommitAsync(CancellationToken ct = default)
    {
        EnsureActive();
        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        completed = true;
    }

    public async Task RollbackAsync(CancellationToken ct = default)
    {
        EnsureActive();
        await transaction.RollbackAsync(ct);
        context.ChangeTracker.Clear();
        completed = true;
    }

    public async ValueTask DisposeAsync()
    {
        if (disposed) return;
        disposed = true;
        try
        {
            if (!completed) await transaction.RollbackAsync();
        }
        finally
        {
            if (!completed) context.ChangeTracker.Clear();
            await transaction.DisposeAsync();
        }
    }

    private void EnsureActive()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (completed) throw new InvalidOperationException("The transaction has already ended.");
    }
}
