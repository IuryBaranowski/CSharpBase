namespace Domain.Exceptions;

public abstract class DomainException(string message) : Exception(message);
public sealed class RequestValidationException(string message) : DomainException(message);
public sealed class NotFoundException(string message) : DomainException(message);
public sealed class UnauthorizedException(string message) : DomainException(message);
public sealed class ForbiddenException(string message) : DomainException(message);
public sealed class BusinessException(string message) : DomainException(message);
public sealed class ConflictException(string message) : DomainException(message);
public sealed class PersistenceException(string message, Exception? inner = null) : Exception(message, inner);
