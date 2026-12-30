using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.AccountLockout.Data.Models;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Data.Infrastructure;

namespace VirtoCommerce.AccountLockout.Data.Repositories;

public class AccountLockoutRepository : DbContextRepositoryBase<AccountLockoutDbContext>, IAccountLockoutRepository
{
    public AccountLockoutRepository(AccountLockoutDbContext dbContext)
        : base(dbContext)
    {
    }

    public IQueryable<UserInactivityStateEntity> UserInactivityStates => DbContext.Set<UserInactivityStateEntity>();

    public IQueryable<LockoutJournalEntryEntity> JournalEntries => DbContext.Set<LockoutJournalEntryEntity>();

    public virtual async Task<IList<UserInactivityStateEntity>> GetStatesByUserIdsAsync(IList<string> userIds)
    {
        if (userIds.Count == 0)
        {
            return [];
        }

        return await UserInactivityStates.AsNoTracking().Where(x => userIds.Contains(x.UserId)).ToListAsync();
    }

    public virtual async Task EnsureStateAsync(string userId)
    {
        if (await StateExistsAsync(userId))
        {
            return;
        }

        var entity = AbstractTypeFactory<UserInactivityStateEntity>.TryCreateInstance();
        entity.UserId = userId;
        DbContext.Add(entity);

        try
        {
            await DbContext.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            DbContext.Entry(entity).State = EntityState.Detached;

            if (!await StateExistsAsync(userId))
            {
                throw;
            }
        }
    }

    public virtual Task<int> SetWarningAsync(string userId, int? expectedWarningDay, int warningDay, DateTime date)
    {
        return UserInactivityStates
            .Where(x => x.UserId == userId && x.LockedDate == null && x.WarningDay == expectedWarningDay)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.WarningDay, warningDay)
                .SetProperty(x => x.WarningDate, date));
    }

    public virtual Task<int> RevertWarningAsync(string userId, int warningDay, int? previousWarningDay, DateTime? previousWarningDate)
    {
        return UserInactivityStates
            .Where(x => x.UserId == userId && x.WarningDay == warningDay)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.WarningDay, previousWarningDay)
                .SetProperty(x => x.WarningDate, previousWarningDate));
    }

    public virtual Task<int> ClearWarningAsync(string userId)
    {
        return UserInactivityStates
            .Where(x => x.UserId == userId && x.WarningDay != null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.WarningDay, (int?)null)
                .SetProperty(x => x.WarningDate, (DateTime?)null));
    }

    public virtual Task<int> SetLockedAsync(string userId, DateTime date)
    {
        return UserInactivityStates
            .Where(x => x.UserId == userId && x.LockedDate == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.LockedDate, date));
    }

    public virtual Task<int> ClearLockedAsync(string userId)
    {
        return UserInactivityStates
            .Where(x => x.UserId == userId && x.LockedDate != null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.LockedDate, (DateTime?)null));
    }

    public virtual Task<int> SetUnlockedAsync(string userId, DateTime date)
    {
        return UpdateUnlockedAsync(UserInactivityStates.Where(x => x.UserId == userId), date);
    }

    public virtual Task<int> ReleaseLockAsync(string userId, DateTime date)
    {
        return UpdateUnlockedAsync(UserInactivityStates.Where(x => x.UserId == userId && x.LockedDate != null), date);
    }

    public virtual Task<int> SetSkipReasonAsync(string userId, string reason)
    {
        return UserInactivityStates
            .Where(x => x.UserId == userId && x.SkipReason != reason)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.SkipReason, reason));
    }

    public virtual Task<int> ClearSkipReasonAsync(string userId)
    {
        return UserInactivityStates
            .Where(x => x.UserId == userId && x.SkipReason != null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.SkipReason, (string)null));
    }

    public virtual Task<int> DeleteStateAsync(string userId)
    {
        return UserInactivityStates
            .Where(x => x.UserId == userId)
            .ExecuteDeleteAsync();
    }

    protected virtual Task<bool> StateExistsAsync(string userId)
    {
        return UserInactivityStates.AnyAsync(x => x.UserId == userId);
    }

    protected virtual Task<int> UpdateUnlockedAsync(IQueryable<UserInactivityStateEntity> states, DateTime date)
    {
        return states.ExecuteUpdateAsync(s => s
            .SetProperty(x => x.LockedDate, (DateTime?)null)
            .SetProperty(x => x.UnlockedDate, date)
            .SetProperty(x => x.WarningDay, (int?)null)
            .SetProperty(x => x.WarningDate, (DateTime?)null));
    }
}
