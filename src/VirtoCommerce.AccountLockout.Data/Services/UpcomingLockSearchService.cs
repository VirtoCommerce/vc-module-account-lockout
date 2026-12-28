using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Security;

namespace VirtoCommerce.AccountLockout.Data.Services;

public class UpcomingLockSearchService(
    IScopedFactory<UserManager<ApplicationUser>> userManagerFactory,
    IUserInactivityStateService stateService,
    IInactivityPolicyResolver policyResolver,
    TimeProvider timeProvider)
    : InactiveUserSearchServiceBase, IUpcomingLockSearchService
{
    public const int DefaultLockWithinDays = 30;
    public const int MaxLockWithinDays = 3650;

    public virtual async Task<InactiveUserSearchResult> SearchAsync(InactiveUserSearchCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var lockBefore = now.AddDays(Math.Clamp(criteria.LockWithinDays ?? DefaultLockWithinDays, 0, MaxLockWithinDays));

        using var userManager = userManagerFactory.Create();
        var query = BuildQuery(userManager.Value.Users, criteria, now);

        var upcomingLocks = new List<InactiveUser>();
        var storesByUserType = (await query.Select(x => new { x.UserType, x.StoreId }).Distinct().ToListAsync())
            .ToLookup(x => x.UserType, x => x.StoreId ?? string.Empty);

        foreach (var stores in storesByUserType)
        {
            var policies = await GetActivePoliciesAsync(stores.Key, stores);

            if (policies.Count == 0)
            {
                continue;
            }

            var earliestInactiveSince = now.AddDays(-policies.Values.Max(x => x.DaysUntilLock));
            var latestInactiveSince = lockBefore.AddDays(-policies.Values.Min(x => x.DaysUntilLock));
            var users = await GetInactiveUsersAsync(query, stores.Key, earliestInactiveSince, latestInactiveSince);

            upcomingLocks.AddRange(await GetUpcomingLocksAsync(users, policies, now, lockBefore));
        }

        return ToPage(upcomingLocks.OrderBy(x => x.ExpectedLockDate).ThenBy(x => x.UserName), criteria);
    }

    protected virtual async Task<IDictionary<string, InactivityPolicy>> GetActivePoliciesAsync(string userType, IEnumerable<string> storeIds)
    {
        var result = new Dictionary<string, InactivityPolicy>(StringComparer.OrdinalIgnoreCase);

        foreach (var storeId in storeIds)
        {
            var policy = await policyResolver.ResolveAsync(userType, storeId);

            if (policy.IsActive)
            {
                result[storeId] = policy;
            }
        }

        return result;
    }

    protected virtual IQueryable<ApplicationUser> BuildQuery(IQueryable<ApplicationUser> users, InactiveUserSearchCriteria criteria, DateTime now)
    {
        var currentTime = new DateTimeOffset(now, TimeSpan.Zero);
        var query = users.AsNoTracking().Where(x => x.LockoutEnabled && (x.LockoutEnd == null || x.LockoutEnd <= currentTime));

        if (!string.IsNullOrEmpty(criteria.StoreId))
        {
            query = query.Where(x => x.StoreId == criteria.StoreId);
        }

        if (!string.IsNullOrEmpty(criteria.UserType))
        {
            query = query.Where(x => x.UserType == criteria.UserType);
        }

        return query;
    }

    protected virtual async Task<IList<ApplicationUser>> GetInactiveUsersAsync(IQueryable<ApplicationUser> query, string userType, DateTime earliestInactiveSince, DateTime latestInactiveSince)
    {
        var unlockedUserIds = await stateService.GetUserIdsUnlockedSinceAsync(earliestInactiveSince);

        return await query
            .Where(x => x.UserType == userType
                && x.CreatedDate <= latestInactiveSince
                && (x.LastLoginDate == null || x.LastLoginDate <= latestInactiveSince)
                && (x.CreatedDate >= earliestInactiveSince || x.LastLoginDate >= earliestInactiveSince || unlockedUserIds.Contains(x.Id)))
            .ToListAsync();
    }

    protected virtual async Task<IList<InactiveUser>> GetUpcomingLocksAsync(IList<ApplicationUser> users, IDictionary<string, InactivityPolicy> policies, DateTime now, DateTime lockBefore)
    {
        var result = new List<InactiveUser>();

        foreach (var chunk in users.Chunk(ChunkSize))
        {
            var states = await stateService.GetByUserIdsAsync(chunk.Select(x => x.Id));

            foreach (var user in chunk)
            {
                states.TryGetValue(user.Id, out var state);

                if (!policies.TryGetValue(user.StoreId ?? string.Empty, out var policy))
                {
                    continue;
                }

                var inactiveUser = ToInactiveUser(user, state);
                inactiveUser.Mode = policy.Mode;
                inactiveUser.ExpectedLockDate = inactiveUser.InactiveSince.AddDays(policy.DaysUntilLock);

                if (inactiveUser.ExpectedLockDate >= now && inactiveUser.ExpectedLockDate <= lockBefore)
                {
                    result.Add(inactiveUser);
                }
            }
        }

        return result;
    }
}
