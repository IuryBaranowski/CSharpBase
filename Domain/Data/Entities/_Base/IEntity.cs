namespace Domain.Entities;

public interface IAuditableEntity
{
    string CreatedBy { get; }
    string UpdatedBy { get; }
    DateTimeOffset CreatedAt { get; }
    DateTimeOffset UpdatedAt { get; }
    DateTimeOffset? DeletedAt { get; }
}

public interface IEntity<TKey> : IAuditableEntity where TKey : notnull
{
    TKey Id { get; }
}
