using Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
public abstract class BaseController(ICurrentUser currentUser) : ControllerBase
{
    protected ICurrentUser CurrentUser => currentUser;
    protected string CorrelationId => HttpContext.TraceIdentifier;
}
