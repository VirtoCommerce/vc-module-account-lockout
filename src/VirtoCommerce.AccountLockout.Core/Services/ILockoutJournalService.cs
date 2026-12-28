using System;
using System.Threading.Tasks;
using VirtoCommerce.AccountLockout.Core.Models;

namespace VirtoCommerce.AccountLockout.Core.Services;

public interface ILockoutJournalService
{
    Task AddAsync(LockoutJournalEntry entry);

    Task<bool> IsLockRecordedAsync(string userId, DateTime lockedDate);
}
