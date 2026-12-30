using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.Platform.Core.Security;
using Permissions = VirtoCommerce.AccountLockout.Core.ModuleConstants.Security.Permissions;

namespace VirtoCommerce.AccountLockout.Web.Controllers.Api;

[Authorize]
[Route("api/account-lockout")]
public class AccountLockoutController(
    ILockoutJournalSearchService journalSearchService,
    ILockedUserSearchService lockedUserSearchService,
    IUpcomingLockSearchService upcomingLockSearchService,
    IInactivityPolicyResolver policyResolver,
    UserManager<ApplicationUser> userManager)
    : Controller
{
    /// <summary>
    /// Search the journal of lockout decisions
    /// </summary>
    [HttpPost]
    [Route("journal/search")]
    [Authorize(Permissions.Read)]
    public async Task<ActionResult<LockoutJournalSearchResult>> SearchJournal([FromBody] LockoutJournalSearchCriteria criteria)
    {
        return Ok(await journalSearchService.SearchAsync(criteria));
    }

    /// <summary>
    /// Search the users locked for inactivity
    /// </summary>
    [HttpPost]
    [Route("locked/search")]
    [Authorize(Permissions.Read)]
    public async Task<ActionResult<InactiveUserSearchResult>> SearchLocked([FromBody] InactiveUserSearchCriteria criteria)
    {
        return Ok(await lockedUserSearchService.SearchAsync(criteria));
    }

    /// <summary>
    /// Search the users whose inactivity period ends within the given days ahead (30 by default), warned or not; in the mode NotifyOnly also the users whose lock date has passed
    /// </summary>
    [HttpPost]
    [Route("upcoming/search")]
    [Authorize(Permissions.Read)]
    public async Task<ActionResult<InactiveUserSearchResult>> SearchUpcoming([FromBody] InactiveUserSearchCriteria criteria)
    {
        return Ok(await upcomingLockSearchService.SearchAsync(criteria));
    }

    /// <summary>
    /// Get the inactivity policy that applies to a user
    /// </summary>
    [HttpGet]
    [Route("users/{userId}/policy")]
    [Authorize(Permissions.Read)]
    public async Task<ActionResult<InactivityPolicy>> GetUserPolicy([FromRoute] string userId)
    {
        var user = await userManager.FindByIdAsync(userId);

        if (user == null)
        {
            return NotFound();
        }

        return Ok(await policyResolver.ResolveAsync(user.UserType, user.StoreId));
    }
}
