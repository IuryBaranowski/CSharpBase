using System.Security.Claims;
using Domain.Interfaces;

namespace Api.Resources;

internal sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;
    public Guid? Id => IsAuthenticated && Guid.TryParse(Principal?.FindFirstValue("sub"), out var id) ? id : null;
    public string? UserName => Principal?.Identity?.Name;
    public IReadOnlyList<string> Roles => Principal?.FindAll("role").Select(c => c.Value).ToArray() ?? [];
}
