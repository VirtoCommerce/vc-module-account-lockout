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

    protected const int ChunkSize = 500;

    public virtual async Task<InactiveUserSearchResult> SearchAsync(InactiveUserSearchCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var lockBefore = now.AddDays(Math.Clamp(criteria.LockWithinDays ?? DefaultLockWithinDays, 0, MaxLockWithinDays));

        using var userManager = userManagerFactory.Create();
        var query = BuildQuery(userManager.Value.Users, criteria, now);

        var upcomingLocks = new List<InactiveUser>();
        var userGroups = (await query.Select(x => new { x.UserType, x.IsAdministrator, x.StoreId }).Distinct().ToListAsync())
            .GroupBy(x => InactivityPolicyResolver.GetPolicyUserType(x.UserType, x.IsAdministrator), StringComparer.OrdinalIgnoreCase);

        foreach (var userGroup in userGroups)
        {
            var userTypes = userGroup.Where(x => !x.IsAdministrator).Select(x => x.UserType).Distinct().ToList();
            var userQuery = FilterByUserType(query, userTypes, userGroup.Any(x => x.IsAdministrator));
            var policies = await GetActivePoliciesAsync(userGroup.Key, userGroup.Select(x => x.StoreId ?? string.Empty).Distinct());

            if (policies.Count == 0)
            {
                continue;
            }

            foreach (var group in policies.GroupBy(x => (x.Value.DaysUntilLock, IncludesOverdue(x.Value))))
            {
                var (daysUntilLock, includesOverdue) = group.Key;
                DateTime? earliestInactiveSince = includesOverdue ? null : now.AddDays(-daysUntilLock);
                var latestInactiveSince = lockBefore.AddDays(-daysUntilLock);
                var users = await GetInactiveUsersAsync(userQuery, group.Select(x => x.Key).ToList(), earliestInactiveSince, latestInactiveSince);

                upcomingLocks.AddRange(await GetUpcomingLocksAsync(users, policies, now, lockBefore));
            }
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

    protected static bool IncludesOverdue(InactivityPolicy policy)
    {
        return policy.Mode == InactivityLockoutMode.NotifyOnly;
    }

    protected virtual IQueryable<ApplicationUser> FilterByUserType(IQueryable<ApplicationUser> query, IList<string> userTypes, bool includesAdministrators)
    {
        var namedUserTypes = userTypes.Where(x => !string.IsNullOrEmpty(x)).ToList();
        var includesNoUserType = namedUserTypes.Count < userTypes.Count;

        return query.Where(x => (includesAdministrators && x.IsAdministrator)
            || (!x.IsAdministrator && (namedUserTypes.Contains(x.UserType) || (includesNoUserType && (x.UserType == null || x.UserType == string.Empty)))));
    }

    protected virtual async Task<IList<ApplicationUser>> GetInactiveUsersAsync(IQueryable<ApplicationUser> query, IList<string> storeIds,
        DateTime? earliestInactiveSince, DateTime latestInactiveSince)
    {
        var namedStoreIds = storeIds.Where(x => x != string.Empty).ToList();
        var includesNoStore = namedStoreIds.Count < storeIds.Count;

        query = query
            .Where(x => namedStoreIds.Contains(x.StoreId) || (includesNoStore && (x.StoreId == null || x.StoreId == string.Empty)))
            .Where(x => x.CreatedDate <= latestInactiveSince && (x.LastLoginDate == null || x.LastLoginDate <= latestInactiveSince));

        if (earliestInactiveSince is { } earliest)
        {
            var unlockedUserIds = await stateService.GetUserIdsUnlockedSinceAsync(earliest);
            query = query.Where(x => x.CreatedDate >= earliest || x.LastLoginDate >= earliest || unlockedUserIds.Contains(x.Id));
        }

        return await query
            .Select(x => new ApplicationUser
            {
                Id = x.Id,
                UserName = x.UserName,
                Email = x.Email,
                StoreId = x.StoreId,
                UserType = x.UserType,
                IsAdministrator = x.IsAdministrator,
                CreatedDate = x.CreatedDate,
                LastLoginDate = x.LastLoginDate,
            })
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

                if ((inactiveUser.ExpectedLockDate >= now || IncludesOverdue(policy)) && inactiveUser.ExpectedLockDate <= lockBefore)
                {
                    result.Add(inactiveUser);
                }
            }
        }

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
