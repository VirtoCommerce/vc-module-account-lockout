using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.AccountLockout.Data.Models;
using VirtoCommerce.AccountLockout.Data.Repositories;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Security;

namespace VirtoCommerce.AccountLockout.Data.Services;

public class LockedUserSearchService(
    Func<IAccountLockoutRepository> repositoryFactory,
    IScopedFactory<UserManager<ApplicationUser>> userManagerFactory,
    TimeProvider timeProvider)
    : InactiveUserSearchServiceBase, ILockedUserSearchService
{
    public virtual async Task<InactiveUserSearchResult> SearchAsync(InactiveUserSearchCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        var (totalCount, states) = string.IsNullOrEmpty(criteria.StoreId) && string.IsNullOrEmpty(criteria.UserType)
            ? await GetPageAsync(criteria)
            : await GetFilteredPageAsync(criteria);

        var users = await GetLockedUsersAsync(states.Select(x => x.UserId).ToList());

        var result = AbstractTypeFactory<InactiveUserSearchResult>.TryCreateInstance();
        result.TotalCount = totalCount;
        result.Results = states
            .Where(x => users.ContainsKey(x.UserId))
            .Select(x => ToInactiveUser(users[x.UserId], x))
            .ToList();

        return result;
    }

    protected virtual async Task<(int TotalCount, IList<UserInactivityState> States)> GetPageAsync(InactiveUserSearchCriteria criteria)
    {
        using var repository = repositoryFactory();
        var query = repository.UserInactivityStates.AsNoTracking().Where(x => x.LockedDate != null);

        var totalCount = await query.CountAsync();
        var states = criteria.Take > 0
            ? await query.OrderByDescending(x => x.LockedDate).ThenBy(x => x.UserId).Skip(criteria.Skip).Take(criteria.Take).ToListAsync()
            : [];

        return (totalCount, states.Select(ToModel).ToList());
    }

    protected virtual async Task<(int TotalCount, IList<UserInactivityState> States)> GetFilteredPageAsync(InactiveUserSearchCriteria criteria)
    {
        var userIds = await GetLockedUserIdsAsync(criteria);

        using var repository = repositoryFactory();
        var states = (await repository.UserInactivityStates.AsNoTracking().Where(x => x.LockedDate != null).ToListAsync())
            .Where(x => userIds.Contains(x.UserId))
            .OrderByDescending(x => x.LockedDate)
            .ThenBy(x => x.UserId, StringComparer.Ordinal)
            .ToList();

        return (states.Count, states.Skip(criteria.Skip).Take(Math.Max(criteria.Take, 0)).Select(ToModel).ToList());
    }

    protected virtual async Task<ISet<string>> GetLockedUserIdsAsync(InactiveUserSearchCriteria criteria)
    {
        using var userManager = userManagerFactory.Create();
        var query = GetLockedUsers(userManager.Value.Users);

        if (!string.IsNullOrEmpty(criteria.StoreId))
        {
            query = query.Where(x => x.StoreId == criteria.StoreId);
        }

        if (!string.IsNullOrEmpty(criteria.UserType))
        {
            query = query.Where(x => x.UserType == criteria.UserType);
        }

        return (await query.Select(x => x.Id).ToListAsync()).ToHashSet();
    }

    protected virtual async Task<IDictionary<string, ApplicationUser>> GetLockedUsersAsync(IList<string> userIds)
    {
        using var userManager = userManagerFactory.Create();

        return await GetLockedUsers(userManager.Value.Users).Where(x => userIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
    }

    protected virtual IQueryable<ApplicationUser> GetLockedUsers(IQueryable<ApplicationUser> users)
    {
        var currentTime = timeProvider.GetUtcNow();

        return users.AsNoTracking().Where(x => x.LockoutEnabled && x.LockoutEnd > currentTime);
    }

    private static UserInactivityState ToModel(UserInactivityStateEntity entity)
    {
        return entity.ToModel(AbstractTypeFactory<UserInactivityState>.TryCreateInstance());
    }
}
