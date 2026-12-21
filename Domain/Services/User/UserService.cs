using Domain.Entities;
using Domain.Exceptions;
using Domain.Repository;

namespace Domain.Services;

public sealed class UserService(IUserRepository users, IPasswordService passwords) : BaseService<User, IUserRepository>(users), IUserService
{
    public async Task<Guid?> AuthenticateAsync(string name, string password, CancellationToken ct)
    {
        var user = await Repository.FindByNameAsync(name.Trim().ToUpperInvariant(), ct);
        return passwords.Verify(user, password) ? user?.Id : null;
    }

    public async Task CreateAsync(string name, string password, CancellationToken ct)
    {
        name = name.Trim().ToUpperInvariant();
        if (name.Length is 0 or > 100 || string.IsNullOrWhiteSpace(password) || password.Length is < 12 or > 256)
            throw new RequestValidationException("Enter a username of 1 to 100 characters and a password of 12 to 256 characters.");

        if (await Repository.IsNameReservedAsync(name, ct))
            throw new ConflictException("This username is already taken.");

        var user = new User { UserName = name, PasswordHash = string.Empty };
        user.PasswordHash = passwords.Hash(user, password);
        await InsertAsync(user, ct);
    }
}
