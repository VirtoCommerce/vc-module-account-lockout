using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using VirtoCommerce.AccountLockout.Data.Models;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.AccountLockout.Data.Repositories;

public interface IAccountLockoutRepository : IRepository
{
    IQueryable<UserInactivityStateEntity> UserInactivityStates { get; }

    IQueryable<LockoutJournalEntryEntity> JournalEntries { get; }

    Task<IList<UserInactivityStateEntity>> GetStatesByUserIdsAsync(IList<string> userIds);

    Task EnsureStateAsync(string userId);

    Task<int> SetWarningAsync(string userId, int? expectedWarningDay, int warningDay, DateTime date);

    Task<int> RevertWarningAsync(string userId, int warningDay, int? previousWarningDay, DateTime? previousWarningDate);

    Task<int> ClearWarningAsync(string userId);

    Task<int> SetLockedAsync(string userId, DateTime date);

    Task<int> ClearLockedAsync(string userId);

    Task<int> SetUnlockedAsync(string userId, DateTime date);

    Task<int> ReleaseLockAsync(string userId, DateTime date);

    Task<int> SetSkipReasonAsync(string userId, string reason);

    Task<int> ClearSkipReasonAsync(string userId);

    Task<int> DeleteStateAsync(string userId);
}
