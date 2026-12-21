namespace Domain.Entities;

using System.ComponentModel.DataAnnotations;

public abstract class BaseEntity : IEntity<Guid>
{
    [Key]
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public uint Version { get; init; }
    public string CreatedBy { get; private set; } = null!;
    public string UpdatedBy { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
}
