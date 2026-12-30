using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using VirtoCommerce.AccountLockout.Core;
using VirtoCommerce.AccountLockout.Core.Events;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Security;

namespace VirtoCommerce.AccountLockout.Data.Services;

public class InactivityLockoutService(
    IUserInactivityStateService stateService,
    ILockoutJournalService journalService,
    IEventPublisher eventPublisher,
    IScopedFactory<UserManager<ApplicationUser>> userManagerFactory,
    IScopedFactory<IUserLockoutService> userLockoutServiceFactory,
    IScopedFactory<IUserSessionsService> userSessionsServiceFactory,
    ILogger<InactivityLockoutService> logger)
    : IInactivityLockoutService
{
    public const string SystemInitiator = "system";

    public virtual async Task<bool> WarnAsync(ApplicationUser user, InactivityPolicy policy, InactivityDecision decision, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(decision);

        if (!await stateService.TryMarkWarningAsync(user.Id, decision.PreviousWarningDay, decision.WarningDay, now))
        {
            return false;
        }

        try
        {
            await eventPublisher.Publish(new UserInactivityWarnedEvent
            {
                User = user,
                Policy = policy,
                InactiveSince = decision.InactiveSince,
                LockDate = decision.LockDate,
                WarningDay = decision.WarningDay,
                DaysLeft = decision.DaysLeft,
            });
        }
        catch
        {
            await stateService.RevertWarningAsync(user.Id, decision.WarningDay, decision.PreviousWarningDay, decision.PreviousWarningDate);
            throw;
        }

        try
        {
            await journalService.AddAsync(CreateEntry(user, policy, decision, LockoutJournalEventType.WarningSent, now,
                $"Warning {decision.WarningDay} day(s) before the lock on {decision.LockDate:yyyy-MM-dd}; mode {policy.Mode}"));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Account lockout: user {UserId} is warned, but the journal entry failed", user.Id);
        }

        return true;
    }

    public virtual async Task<bool> LockAsync(ApplicationUser user, InactivityPolicy policy, InactivityDecision decision, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(decision);

        if (!await stateService.TryMarkLockedAsync(user.Id, now))
        {
            return false;
        }

        ApplicationUser currentUser;
        IdentityResult result;

        try
        {
            currentUser = await FindUserAsync(user.Id);

            if (await ReleaseLockMarkIfNotDueAsync(user, currentUser, now))
            {
                return false;
            }

            using var userLockoutService = userLockoutServiceFactory.Create();
            result = await userLockoutService.Value.LockAsync(currentUser);

            if (!result.Succeeded && !IsLockedWithLiveSessions(result))
            {
                logger.LogWarning("Account lockout: failed to lock user {UserId} for inactivity: {@Errors}", user.Id, result.Errors);
                await stateService.RevertLockAsync(user.Id);
                await RecordRejectedLockAsync(currentUser, policy, decision, result, now);
                return false;
            }
        }
        catch (Exception ex)
        {
            currentUser = await FindUserAsync(user.Id);

            if (currentUser == null || !InactivityEvaluator.IsLocked(currentUser, now))
            {
                await stateService.RevertLockAsync(user.Id);
                throw;
            }

            logger.LogError(ex, "Account lockout: user {UserId} is locked, but the lock ended with an error", user.Id);
            result = await TryTerminateSessionsAsync(user.Id) ? IdentityResult.Success : IdentityResult.Failed(CommonErrorDescriber.SessionsNotTerminated());
        }

        logger.LogInformation("Account lockout: user {UserId} locked for inactivity since {InactiveSince}", user.Id, decision.InactiveSince);

        var details = $"Inactive {policy.DaysUntilLock} day(s)";

        if (!result.Succeeded)
        {
            details += "; the sessions of the user could not be terminated";
        }

        if (string.IsNullOrEmpty(currentUser.Email))
        {
            details += "; the user has no e-mail, no notification is sent";
        }

        try
        {
            await journalService.AddAsync(CreateEntry(currentUser, policy, decision, LockoutJournalEventType.Locked, now, details));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Account lockout: user {UserId} is locked, but the journal entry failed", user.Id);
        }

        try
        {
            await eventPublisher.Publish(new UserLockedForInactivityEvent
            {
                User = currentUser,
                Policy = policy,
                InactiveSince = decision.InactiveSince,
                LockDate = decision.LockDate,
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Account lockout: user {UserId} is locked, but the lock notice failed", user.Id);
        }

        return true;
    }

    public virtual async Task SkipAsync(ApplicationUser user, InactivityPolicy policy, InactivityDecision decision, string reason, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(decision);

        if (await stateService.TrySetSkipReasonAsync(user.Id, reason))
        {
            await journalService.AddAsync(CreateEntry(user, policy, decision, LockoutJournalEventType.Skipped, now, reason));
        }
    }

    public virtual async Task RecordUnlockAsync(ApplicationUser user, string initiator, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(user);

        await stateService.MarkUnlockedAsync(user.Id, now);
        await WriteUnlockAsync(user, initiator, now);
    }

    public virtual async Task ReconcileLockAsync(ApplicationUser user, DateTime lockedDate, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (await journalService.IsLockRecordedAsync(user.Id, lockedDate))
        {
            await RecordMissedUnlockAsync(user, now);
        }
        else
        {
            await RevertInterruptedLockAsync(user);
        }
    }

    public virtual async Task RecordMissingLockAsync(ApplicationUser user, InactivityPolicy policy, DateTime inactiveSince, DateTime lockedDate)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(policy);

        logger.LogWarning("Account lockout: the lock of user {UserId} was not journalled; the entry is added without a notice", user.Id);

        var entry = CreateEntry(user, LockoutJournalEventType.Locked, lockedDate, "Journalled by a later run with the current policy; no notice is sent");
        entry.InactiveSince = inactiveSince;
        entry.PolicyDays = policy.DaysUntilLock;

        await journalService.AddAsync(entry);
    }

    protected virtual async Task RecordRejectedLockAsync(ApplicationUser user, InactivityPolicy policy, InactivityDecision decision, IdentityResult result, DateTime now)
    {
        if (await stateService.TrySetSkipReasonAsync(user.Id, ModuleConstants.SkipReasons.LockRejected))
        {
            var errors = string.Join(", ", result.Errors.Select(x => x.Code));
            await journalService.AddAsync(CreateEntry(user, policy, decision, LockoutJournalEventType.Skipped, now,
                $"{ModuleConstants.SkipReasons.LockRejected}: the platform refused to save the user ({errors}); the next runs try again without a new entry"));
        }
    }

    protected virtual async Task RecordMissedUnlockAsync(ApplicationUser user, DateTime now)
    {
        if (await stateService.TryMarkUnlockedAsync(user.Id, now))
        {
            await WriteUnlockAsync(user, SystemInitiator, now);
        }
    }

    protected virtual async Task RevertInterruptedLockAsync(ApplicationUser user)
    {
        logger.LogWarning("Account lockout: the lock of user {UserId} was interrupted before it was journalled; the next run repeats it", user.Id);
        await stateService.RevertLockAsync(user.Id);
    }

    protected virtual async Task WriteUnlockAsync(ApplicationUser user, string initiator, DateTime now)
    {
        var entry = CreateEntry(user, LockoutJournalEventType.Unlocked, now, "The inactivity period starts again");
        entry.Initiator = string.IsNullOrEmpty(initiator) ? SystemInitiator : initiator;

        await journalService.AddAsync(entry);

        await eventPublisher.Publish(new UserInactivityPeriodRestartedEvent
        {
            User = user,
            Initiator = entry.Initiator,
        });
    }

    protected virtual async Task<ApplicationUser> FindUserAsync(string userId)
    {
        using var userManager = userManagerFactory.Create();

        return await userManager.Value.FindByIdAsync(userId);
    }

    protected virtual async Task<bool> TryTerminateSessionsAsync(string userId)
    {
        try
        {
            using var userSessionsService = userSessionsServiceFactory.Create();
            await userSessionsService.Value.TerminateAllUserSessionsOrThrow(userId);

            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Account lockout: user {UserId} is locked, but their sessions could not be terminated", userId);

            return false;
        }
    }

    protected static bool IsLockedWithLiveSessions(IdentityResult result)
    {
        return result.Errors.Any(x => x.Code == CommonErrorDescriber.SessionsNotTerminatedCode);
    }

    protected virtual async Task<bool> ReleaseLockMarkIfNotDueAsync(ApplicationUser evaluatedUser, ApplicationUser currentUser, DateTime now)
    {
        if (currentUser == null)
        {
            await stateService.DeleteAsync(evaluatedUser.Id);
            return true;
        }

        if (!IsStillDueForLock(evaluatedUser, currentUser, now))
        {
            await stateService.RevertLockAsync(evaluatedUser.Id);
            return true;
        }

        return false;
    }

    protected virtual bool IsStillDueForLock(ApplicationUser evaluatedUser, ApplicationUser currentUser, DateTime now)
    {
        return currentUser.LockoutEnabled
            && !InactivityEvaluator.IsLocked(currentUser, now)
            && currentUser.LastLoginDate == evaluatedUser.LastLoginDate;
    }

    protected virtual LockoutJournalEntry CreateEntry(ApplicationUser user, InactivityPolicy policy, InactivityDecision decision, LockoutJournalEventType eventType, DateTime now, string details)
    {
        var entry = CreateEntry(user, eventType, now, details);
        entry.InactiveSince = decision.InactiveSince;
        entry.PolicyDays = policy.DaysUntilLock;

        return entry;
    }

    protected virtual LockoutJournalEntry CreateEntry(ApplicationUser user, LockoutJournalEventType eventType, DateTime now, string details)
    {
        var entry = AbstractTypeFactory<LockoutJournalEntry>.TryCreateInstance();
        entry.UserId = user.Id;
        entry.StoreId = user.StoreId;
        entry.UserType = user.UserType;
        entry.EventType = eventType;
        entry.Reason = ModuleConstants.Reasons.Inactivity;
        entry.EventDate = now;
        entry.Initiator = SystemInitiator;
        entry.Details = details;

        return entry;
    }
}
