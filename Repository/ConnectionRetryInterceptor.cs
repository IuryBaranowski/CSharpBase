using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Repository;

// Only retry opening a connection. Never replay writes or an in-flight transaction.
public sealed class ConnectionRetryInterceptor(int retries) : DbConnectionInterceptor
{
    public override async ValueTask<InterceptionResult> ConnectionOpeningAsync(
        DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
        CancellationToken cancellationToken = default)
    {
        if (result.IsSuppressed || retries == 0) return result;
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await connection.OpenAsync(cancellationToken);
                return InterceptionResult.Suppress();
            }
            catch (NpgsqlException ex) when (ex.IsTransient && attempt < retries)
            {
                await Task.Delay((200 << attempt) + Random.Shared.Next(100), cancellationToken);
            }
        }
    }
}
