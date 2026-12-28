using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.AccountLockout.Data.Repositories;
using VirtoCommerce.Platform.Core.Security.Search;

namespace VirtoCommerce.AccountLockout.Data.Services;

public class UpcomingLockSearchService(
    Func<IAccountLockoutRepository> repositoryFactory,
    IUserSearchService userSearchService,
    IInactivityPolicyResolver policyResolver,
    TimeProvider timeProvider)
    : InactiveUserSearchServiceBase(userSearchService), IUpcomingLockSearchService
{
    public virtual async Task<InactiveUserSearchResult> SearchAsync(InactiveUserSearchCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        using var repository = repositoryFactory();
        var states = (await repository.UserInactivityStates.AsNoTracking()
                .Where(x => x.WarningDay != null && x.LockedDate == null)
                .ToListAsync())
            .ToDictionary(x => x.UserId, x => x.ToModel(new UserInactivityState()));

        var users = await GetMatchingUsersAsync(states.Keys.ToList(), criteria);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var rows = new List<InactiveUser>();

        foreach (var user in users.Where(x => !InactivityEvaluator.IsLocked(x, now)))
        {
            var policy = await policyResolver.ResolveAsync(user.UserType, user.StoreId);

            if (!policy.IsActive)
            {
                continue;
            }

            var row = ToInactiveUser(user, states[user.Id]);
            row.Mode = policy.Mode;
            row.ExpectedLockDate = row.InactiveSince.AddDays(policy.DaysUntilLock);

            if (criteria.LockWithinDays == null || row.ExpectedLockDate <= now.AddDays(criteria.LockWithinDays.Value))
            {
                rows.Add(row);
            }
        }

        return ToPage(rows.OrderBy(x => x.ExpectedLockDate).ThenBy(x => x.UserName), criteria);
    }
}
