namespace Domain.Services;

public interface IUserService
{
    Task<Guid?> AuthenticateAsync(string name, string password, CancellationToken ct);
    Task CreateAsync(string name, string password, CancellationToken ct);
}
