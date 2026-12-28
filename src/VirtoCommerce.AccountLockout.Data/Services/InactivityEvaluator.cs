using System;
using System.Linq;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.Platform.Core.Security;

namespace VirtoCommerce.AccountLockout.Data.Services;

public static class InactivityEvaluator
{
    public static InactivityDecision Evaluate(ApplicationUser user, UserInactivityState state, InactivityPolicy policy, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(policy);

        var decision = new InactivityDecision();

        if (IsLocked(user, now))
        {
            return decision;
        }

        if (state?.LockedDate != null)
        {
            decision.Action = InactivityAction.ReconcileLock;
            return decision;
        }

        if (!policy.IsActive)
        {
            return decision;
        }

        decision.InactiveSince = GetInactiveSince(user, state);
        decision.LockDate = decision.InactiveSince.AddDays(policy.DaysUntilLock);

        var daysLeft = (int)Math.Ceiling((decision.LockDate - now).TotalDays);
        decision.ClearWarning = IsWarningOutdated(state, decision.InactiveSince, daysLeft);

        if (!decision.ClearWarning)
        {
            decision.PreviousWarningDay = state?.WarningDay;
            decision.PreviousWarningDate = state?.WarningDate;
        }

        if (!user.LockoutEnabled)
        {
            decision.Action = InactivityAction.Skip;
            return decision;
        }

        decision.ClearSkipReason = state?.SkipReason != null;

        if (now >= decision.LockDate)
        {
            decision.Action = policy.Mode == InactivityLockoutMode.Lock ? InactivityAction.Lock : InactivityAction.None;
            return decision;
        }

        decision.DaysLeft = daysLeft;

        if (!string.IsNullOrEmpty(user.Email) && TryGetDueWarningDay(policy, decision, out var warningDay))
        {
            decision.Action = InactivityAction.Warn;
            decision.WarningDay = warningDay;
        }

        return decision;
    }

    public static bool IsLocked(ApplicationUser user, DateTime now)
    {
        return user.LockoutEnd.HasValue && user.LockoutEnd.Value.UtcDateTime > now;
    }

    public static DateTime GetInactiveSince(ApplicationUser user, UserInactivityState state)
    {
        var result = user.CreatedDate;

        if (user.LastLoginDate > result)
        {
            result = user.LastLoginDate.Value;
        }

        if (state?.UnlockedDate > result)
        {
            result = state.UnlockedDate.Value;
        }

        return result;
    }

    private static bool IsWarningOutdated(UserInactivityState state, DateTime inactiveSince, int daysLeft)
    {
        return state?.WarningDay != null && (state.WarningDate == null || state.WarningDate < inactiveSince || state.WarningDay < daysLeft);
    }

    private static bool TryGetDueWarningDay(InactivityPolicy policy, InactivityDecision decision, out int warningDay)
    {
        var dueWarningDays = policy.WarningDays.Where(x => x >= decision.DaysLeft).ToList();
        warningDay = dueWarningDays.Count > 0 ? dueWarningDays.Min() : 0;

        return dueWarningDays.Count > 0 && (decision.PreviousWarningDay == null || warningDay < decision.PreviousWarningDay);
    }
}
