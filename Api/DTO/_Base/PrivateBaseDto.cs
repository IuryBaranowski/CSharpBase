namespace Api.DTO;

public abstract record PrivateBaseDto(Guid Id, string CreatedBy, DateTimeOffset CreatedAt,
    string UpdatedBy, DateTimeOffset UpdatedAt, DateTimeOffset? DeletedAt, uint Version) : PublicBaseDto(Id);
