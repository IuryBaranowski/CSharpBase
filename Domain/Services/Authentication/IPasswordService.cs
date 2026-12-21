using Domain.Entities;

namespace Domain.Services;

public interface IPasswordService
{
    string Hash(User user, string password);
    bool Verify(User? user, string password);
}
