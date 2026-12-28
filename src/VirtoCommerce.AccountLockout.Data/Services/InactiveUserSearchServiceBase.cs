using System;
using System.Collections.Generic;
using System.Linq;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Security;

namespace VirtoCommerce.AccountLockout.Data.Services;

public abstract class InactiveUserSearchServiceBase
{
    protected const int ChunkSize = 500;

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
