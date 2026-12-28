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
            case InactivityAction.RecordUnlock:
                await lockoutService.RecordUnlockAsync(user, InactivityLockoutService.SystemInitiator, now);
                break;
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
