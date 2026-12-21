using Domain.Exceptions;

namespace Domain.SearchParameter;

public class BaseSearchParameter
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string OrderBy { get; init; } = "Id";
    public bool IsDesc { get; init; }

    public void Validate()
    {
        if (Page < 1 || PageSize is < 1 or > 100)
            throw new RequestValidationException("Page numbers start at 1. Page size must be between 1 and 100.");
        if (string.IsNullOrWhiteSpace(OrderBy))
            throw new RequestValidationException("Specify a sort field.");
    }
}
