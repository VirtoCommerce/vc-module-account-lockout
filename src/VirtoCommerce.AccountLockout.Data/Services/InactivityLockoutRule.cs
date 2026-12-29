using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using VirtoCommerce.AccountLockout.Core;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.Platform.Core.Security;

namespace VirtoCommerce.AccountLockout.Data.Services;

public class InactivityLockoutRule(
    IInactivityPolicyResolver policyResolver,
    IUserInactivityStateService stateService,
    IInactivityLockoutService lockoutService,
    ILockoutJournalService journalService,
    ILogger<InactivityLockoutRule> logger)
    : ILockoutRule
{
    private readonly HashSet<(string UserType, string StoreId)> _reportedInvalidPolicies = [];

    public virtual async Task ProcessAsync(IReadOnlyCollection<ApplicationUser> users, DateTime now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(users);

        if (users.Count == 0)
        {
            return;
        }

        var states = await stateService.GetByUserIdsAsync(users.Select(x => x.Id));
        await RecordMissingLocksAsync(users, states, now);

        foreach (var user in users)
        {
            cancellationToken.ThrowIfCancellationRequested();

            states.TryGetValue(user.Id, out var state);

            try
            {
                await ProcessUserAsync(user, state, now);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Account lockout: failed to process user {UserId}", user.Id);
            }
        }
    }

    protected virtual async Task ProcessUserAsync(ApplicationUser user, UserInactivityState state, DateTime now)
    {
        var policy = await policyResolver.ResolveAsync(user.UserType, user.StoreId);
        ReportInvalidPolicy(user, policy);

        var decision = InactivityEvaluator.Evaluate(user, state, policy, now);

        if (decision.ClearSkipReason)
        {
            await stateService.ClearSkipReasonAsync(user.Id);
        }

        if (decision.ClearWarning)
        {
            await stateService.ClearWarningAsync(user.Id);
        }

        switch (decision.Action)
        {
            case InactivityAction.Warn:
                await lockoutService.WarnAsync(user, policy, decision, now);
                break;
            case InactivityAction.Lock:
                await lockoutService.LockAsync(user, policy, decision, now);
                break;
            case InactivityAction.Skip:
                await lockoutService.SkipAsync(user, policy, decision, ModuleConstants.SkipReasons.LockoutDisabled, now);
                break;
            case InactivityAction.ReconcileLock:
                await lockoutService.ReconcileLockAsync(user, state.LockedDate.Value, now);
                break;
        }
    }

    protected virtual async Task RecordMissingLocksAsync(IReadOnlyCollection<ApplicationUser> users, IDictionary<string, UserInactivityState> states, DateTime now)
    {
        var lockedUsers = users
            .Where(x => InactivityEvaluator.IsLocked(x, now))
            .Select(x => (User: x, State: states.TryGetValue(x.Id, out var state) ? state : null))
            .Where(x => x.State?.LockedDate != null)
            .ToList();

        if (lockedUsers.Count == 0)
        {
            return;
        }

        var lastLockDates = await journalService.GetLastLockDatesAsync(lockedUsers.Select(x => x.User.Id));

        foreach (var (user, state) in lockedUsers)
        {
            if (lastLockDates.TryGetValue(user.Id, out var lastLockDate) && lastLockDate >= state.LockedDate)
            {
                continue;
            }

            try
            {
                var policy = await policyResolver.ResolveAsync(user.UserType, user.StoreId);
                await lockoutService.RecordMissingLockAsync(user, policy, InactivityEvaluator.GetInactiveSince(user, state), state.LockedDate.Value);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Account lockout: failed to journal the lock of user {UserId}", user.Id);
            }
        }
    }

    protected virtual void ReportInvalidPolicy(ApplicationUser user, InactivityPolicy policy)
    {
        if (!policy.IsValid && _reportedInvalidPolicies.Add((user.UserType, user.StoreId)))
        {
            logger.LogWarning("Account lockout: the inactivity policy of user type {UserType} in store {StoreId} is not applied: {Error}",
                user.UserType, user.StoreId, policy.ValidationError);
        }
    }
}
