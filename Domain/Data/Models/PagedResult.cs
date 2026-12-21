namespace Domain.Data.Models;

public sealed record PagedResult<T>(IReadOnlyList<T> Rows, int RowCount, int Page, int PageSize)
{
    public int PageCount => RowCount == 0 ? 0 : (RowCount - 1) / PageSize + 1;
}
