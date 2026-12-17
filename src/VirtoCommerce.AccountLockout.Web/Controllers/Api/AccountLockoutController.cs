using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Permissions = VirtoCommerce.AccountLockout.Core.ModuleConstants.Security.Permissions;

namespace VirtoCommerce.AccountLockout.Web.Controllers.Api;

[Authorize]
[Route("api/account-lockout")]
public class AccountLockoutController : Controller
{
    // GET: api/account-lockout
    /// <summary>
    /// Get message
    /// </summary>
    /// <remarks>Return "Hello world!" message</remarks>
    [HttpGet]
    [Route("")]
    [Authorize(Permissions.Read)]
    public ActionResult<string> Get()
    {
        return Ok(new { result = "Hello world!" });
    }
}
