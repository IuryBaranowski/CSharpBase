using Domain.Entities;
using Domain.Repository;
using Microsoft.EntityFrameworkCore;

namespace Repository;

public sealed class UserRepository(AppDbContext context) : BaseRepository<User, Guid>(context), IUserRepository
{
    public Task<User?> FindByNameAsync(string name, CancellationToken ct = default) =>
        Query().SingleOrDefaultAsync(user => user.UserName == name, ct);

    public Task<bool> IsNameReservedAsync(string name, CancellationToken ct = default) =>
        IncludingDeleted.AnyAsync(user => user.UserName == name, ct);
}
