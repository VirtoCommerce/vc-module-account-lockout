using System;
using System.Threading.Tasks;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.Platform.Core.Security;

namespace VirtoCommerce.AccountLockout.Core.Services;

public interface IInactivityLockoutService
{
    Task<bool> WarnAsync(ApplicationUser user, InactivityPolicy policy, InactivityDecision decision, DateTime now);

    Task<bool> LockAsync(ApplicationUser user, InactivityPolicy policy, InactivityDecision decision, DateTime now);

    Task SkipAsync(ApplicationUser user, InactivityPolicy policy, InactivityDecision decision, string reason, DateTime now);

    Task RecordUnlockAsync(ApplicationUser user, string initiator, DateTime now);

    Task ReconcileLockAsync(ApplicationUser user, DateTime lockedDate, DateTime now);

    Task RecordMissingLockAsync(ApplicationUser user, InactivityPolicy policy, DateTime inactiveSince, DateTime lockedDate);
}
