using System.Security.Claims;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Identity.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/identity")]
[Authorize]
public sealed class IdentityController : ControllerBase
{
    [HttpGet("me")]
    public IActionResult GetCurrentUser()
    {
        var roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value);
        var permissions = User.FindAll("permission").Select(c => c.Value);

        return Ok(new
        {
            Email = User.Identity?.Name,
            Roles = roles,
            Permissions = permissions,
        });
    }
}
