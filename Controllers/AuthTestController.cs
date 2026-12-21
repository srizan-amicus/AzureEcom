
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Identity.Web;
using Microsoft.Identity.Web.Resource;
using System.Security.Claims;

namespace EcommerceAPI.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    [ApiVersion("1.0")]
    public class AuthTestController : ControllerBase
    {
        // Test authenticated access and required API scope
        [HttpGet("scope")]
        [Authorize]
        [RequiredScope("access_as_user")]
        public IActionResult TestScope()
        {
            return Ok(new
            {
                Message = "Authentication and scope validation successful.",
                IsAuthenticated = User.Identity?.IsAuthenticated,
                UserId = User.FindFirstValue("oid"),
                UserName = User.FindFirstValue("name"),
                Scopes = User.FindFirstValue("scp")
            });
        }

        // Test Admin authorization
        [HttpGet("admin")]
        [Authorize(Policy = "CanManageProducts")]
        [RequiredScope("access_as_user")]
        public IActionResult TestAdmin()
        {
            return Ok(new
            {
                Message = "Admin authorization successful.",
                IsAuthenticated = User.Identity?.IsAuthenticated,
                UserId = User.FindFirstValue("oid"),
                Roles = User.FindAll("roles")
                    .Select(claim => claim.Value)
                    .ToList()
            });
        }
    }
}
