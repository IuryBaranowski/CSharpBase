using System.Text.Json.Serialization;

namespace Domain.Entities;

public sealed class User : BaseEntity
{
    public required string UserName { get; init; }

    [JsonIgnore]
    public string PasswordHash { get; set; } = null!;
}
