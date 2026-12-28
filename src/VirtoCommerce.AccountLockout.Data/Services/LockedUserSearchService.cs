using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.AccountLockout.Data.Repositories;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Security;

namespace VirtoCommerce.AccountLockout.Data.Services;

public class LockedUserSearchService(
    Func<IAccountLockoutRepository> repositoryFactory,
    IScopedFactory<UserManager<ApplicationUser>> userManagerFactory)
    : InactiveUserSearchServiceBase, ILockedUserSearchService
{
    public virtual async Task<InactiveUserSearchResult> SearchAsync(InactiveUserSearchCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        using var repository = repositoryFactory();
        var states = (await repository.UserInactivityStates.AsNoTracking()
                .Where(x => x.LockedDate != null)
                .ToListAsync())
            .ToDictionary(x => x.UserId, x => x.ToModel(AbstractTypeFactory<UserInactivityState>.TryCreateInstance()));

        var users = await GetMatchingUsersAsync(states.Keys.ToList(), criteria);

        var lockedUsers = users
            .Select(user => ToInactiveUser(user, states[user.Id]))
            .OrderByDescending(x => x.LockedDate)
            .ThenBy(x => x.UserName);

        return ToPage(lockedUsers, criteria);
    }

    protected virtual async Task<IList<ApplicationUser>> GetMatchingUsersAsync(IList<string> userIds, InactiveUserSearchCriteria criteria)
    {
        var result = new List<ApplicationUser>();
        using var userManager = userManagerFactory.Create();

        foreach (var chunk in userIds.Chunk(ChunkSize))
        {
            var query = userManager.Value.Users.AsNoTracking().Where(x => chunk.Contains(x.Id));

            if (!string.IsNullOrEmpty(criteria.StoreId))
            {
                query = query.Where(x => x.StoreId == criteria.StoreId);
            }

            if (!string.IsNullOrEmpty(criteria.UserType))
            {
                query = query.Where(x => x.UserType == criteria.UserType);
            }

            result.AddRange(await query.ToListAsync());
        }

        return result;
    }
}
