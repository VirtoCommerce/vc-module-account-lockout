using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.AccountLockout.Data.Repositories;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Security.Search;

namespace VirtoCommerce.AccountLockout.Data.Services;

public class LockedUserSearchService(
    Func<IAccountLockoutRepository> repositoryFactory,
    IUserSearchService userSearchService)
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

        foreach (var chunk in userIds.Chunk(ChunkSize))
        {
            var userCriteria = new UserSearchCriteria
            {
                ObjectIds = chunk,
                StoreId = criteria.StoreId,
                UserType = criteria.UserType,
                Take = chunk.Length,
            };

            var users = await userSearchService.SearchUsersAsync(userCriteria);
            result.AddRange(users.Results);
        }

        return result;
    }
}
