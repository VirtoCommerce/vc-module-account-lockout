using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.AccountLockout.Data.Repositories;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.AccountLockout.Data.Services;

public class UserInactivityStateService(Func<IAccountLockoutRepository> repositoryFactory) : IUserInactivityStateService
{
    public virtual async Task<IDictionary<string, UserInactivityState>> GetByUserIdsAsync(IEnumerable<string> userIds)
    {
        ArgumentNullException.ThrowIfNull(userIds);

        var ids = userIds.Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();

        using var repository = repositoryFactory();
        var entities = await repository.GetStatesByUserIdsAsync(ids);

        return entities.ToDictionary(x => x.UserId, x => x.ToModel(AbstractTypeFactory<UserInactivityState>.TryCreateInstance()));
    }

    public virtual async Task<IList<string>> GetUserIdsUnlockedSinceAsync(DateTime date)
    {
        using var repository = repositoryFactory();

        return await repository.UserInactivityStates
            .Where(x => x.UnlockedDate >= date)
            .Select(x => x.UserId)
            .ToListAsync();
    }

    public virtual async Task<bool> TryMarkWarningAsync(string userId, int? expectedWarningDay, int warningDay, DateTime date)
    {
        using var repository = repositoryFactory();
        await repository.EnsureStateAsync(userId);

        return await repository.SetWarningAsync(userId, expectedWarningDay, warningDay, date) == 1;
    }

    public virtual async Task RevertWarningAsync(string userId, int warningDay, int? previousWarningDay, DateTime? previousWarningDate)
    {
        using var repository = repositoryFactory();
        await repository.RevertWarningAsync(userId, warningDay, previousWarningDay, previousWarningDate);
    }

    public virtual async Task ClearWarningAsync(string userId)
    {
        using var repository = repositoryFactory();
        await repository.ClearWarningAsync(userId);
    }

    public virtual async Task<bool> TryMarkLockedAsync(string userId, DateTime date)
    {
        using var repository = repositoryFactory();
        await repository.EnsureStateAsync(userId);

        return await repository.SetLockedAsync(userId, date) == 1;
    }

    public virtual async Task RevertLockAsync(string userId)
    {
        using var repository = repositoryFactory();
        await repository.ClearLockedAsync(userId);
    }

    public virtual async Task<bool> TryMarkUnlockedAsync(string userId, DateTime date)
    {
        using var repository = repositoryFactory();

        return await repository.ReleaseLockAsync(userId, date) == 1;
    }

    public virtual async Task MarkUnlockedAsync(string userId, DateTime date)
    {
        using var repository = repositoryFactory();
        await repository.EnsureStateAsync(userId);
        await repository.SetUnlockedAsync(userId, date);
    }

    public virtual async Task<bool> TrySetSkipReasonAsync(string userId, string reason)
    {
        using var repository = repositoryFactory();
        await repository.EnsureStateAsync(userId);

        return await repository.SetSkipReasonAsync(userId, reason) == 1;
    }

    public virtual async Task ClearSkipReasonAsync(string userId)
    {
        using var repository = repositoryFactory();
        await repository.ClearSkipReasonAsync(userId);
    }

    public virtual async Task DeleteAsync(string userId)
    {
        using var repository = repositoryFactory();
        await repository.DeleteStateAsync(userId);
    }
}
