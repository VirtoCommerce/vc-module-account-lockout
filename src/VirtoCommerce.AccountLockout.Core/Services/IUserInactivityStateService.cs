using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using VirtoCommerce.AccountLockout.Core.Models;

namespace VirtoCommerce.AccountLockout.Core.Services;

public interface IUserInactivityStateService
{
    Task<IDictionary<string, UserInactivityState>> GetByUserIdsAsync(IEnumerable<string> userIds);

    Task<IList<string>> GetUserIdsUnlockedSinceAsync(DateTime date);

    Task<bool> TryMarkWarningAsync(string userId, int? expectedWarningDay, int warningDay, DateTime date);

    Task RevertWarningAsync(string userId, int warningDay, int? previousWarningDay, DateTime? previousWarningDate);

    Task ClearWarningAsync(string userId);

    Task<bool> TryMarkLockedAsync(string userId, DateTime date);

    Task RevertLockAsync(string userId);

    Task<bool> TryMarkUnlockedAsync(string userId, DateTime date);

    Task MarkUnlockedAsync(string userId, DateTime date);

    Task<bool> TrySetSkipReasonAsync(string userId, string reason);

    Task ClearSkipReasonAsync(string userId);

    Task DeleteAsync(string userId);
}
