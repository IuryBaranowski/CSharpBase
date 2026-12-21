using Domain.Entities;
namespace Domain.Repository;

public interface IUserRepository : IRepository<User, Guid>
{
    Task<User?> FindByNameAsync(string name, CancellationToken ct = default);
    Task<bool> IsNameReservedAsync(string name, CancellationToken ct = default);
}
