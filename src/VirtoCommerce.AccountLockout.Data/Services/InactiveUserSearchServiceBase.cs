using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Security.Search;

namespace VirtoCommerce.AccountLockout.Data.Services;

public abstract class InactiveUserSearchServiceBase(IUserSearchService userSearchService)
{
    private const int ChunkSize = 500;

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

    protected static InactiveUser ToInactiveUser(ApplicationUser user, UserInactivityState state)
    {
        var result = AbstractTypeFactory<InactiveUser>.TryCreateInstance();
        result.UserId = user.Id;
        result.UserName = user.UserName;
        result.Email = user.Email;
        result.StoreId = user.StoreId;
        result.UserType = user.UserType;
        result.LastLoginDate = user.LastLoginDate;
        result.InactiveSince = InactivityEvaluator.GetInactiveSince(user, state);
        result.LockedDate = state?.LockedDate;
        result.WarningDay = state?.WarningDay;

        return result;
    }

    protected static InactiveUserSearchResult ToPage(IEnumerable<InactiveUser> users, InactiveUserSearchCriteria criteria)
    {
        var list = users.ToList();

        var result = AbstractTypeFactory<InactiveUserSearchResult>.TryCreateInstance();
        result.TotalCount = list.Count;
        result.Results = list.Skip(criteria.Skip).Take(Math.Max(criteria.Take, 0)).ToList();

        return result;
    }
}
