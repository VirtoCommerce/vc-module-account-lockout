using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.AccountLockout.Data.Repositories;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Security.Search;

namespace VirtoCommerce.AccountLockout.Data.Services;

public class LockedUserSearchService(
    Func<IAccountLockoutRepository> repositoryFactory,
    IUserSearchService userSearchService)
    : InactiveUserSearchServiceBase(userSearchService), ILockedUserSearchService
{
    public virtual async Task<InactiveUserSearchResult> SearchAsync(InactiveUserSearchCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        using var repository = repositoryFactory();
        var states = (await repository.UserInactivityStates.AsNoTracking()
                .Where(x => x.LockedDate != null)
                .ToListAsync())
            .ToDictionary(x => x.UserId, x => x.ToModel(new UserInactivityState()));

        var users = await GetMatchingUsersAsync(states.Keys.ToList(), criteria);

        var rows = users
            .Select(user => ToInactiveUser(user, states[user.Id]))
            .OrderByDescending(x => x.LockedDate)
            .ThenBy(x => x.UserName);

        return ToPage(rows, criteria);
    }
}
