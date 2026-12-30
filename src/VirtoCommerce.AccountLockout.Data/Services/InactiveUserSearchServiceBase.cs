using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Security;

namespace VirtoCommerce.AccountLockout.Data.Services;

public abstract class InactiveUserSearchServiceBase
{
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
}
