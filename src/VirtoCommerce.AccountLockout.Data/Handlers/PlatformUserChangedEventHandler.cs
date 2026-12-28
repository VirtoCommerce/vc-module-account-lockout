using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.AccountLockout.Data.Services;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Security.Events;

namespace VirtoCommerce.AccountLockout.Data.Handlers;

public class PlatformUserChangedEventHandler(
    IInactivityLockoutService lockoutService,
    IUserInactivityStateService stateService,
    IScopedFactory<IUserNameResolver> userNameResolverFactory,
    TimeProvider timeProvider,
    ILogger<PlatformUserChangedEventHandler> logger)
    : IEventHandler<UserChangedEvent>
{
    public virtual async Task Handle(UserChangedEvent message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var now = timeProvider.GetUtcNow().UtcDateTime;

        foreach (var entry in message.ChangedEntries)
        {
            try
            {
                await HandleEntryAsync(entry, now);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Account lockout: failed to handle the change of user {UserId}", (entry.NewEntry ?? entry.OldEntry)?.Id);
            }
        }
    }

    protected virtual async Task HandleEntryAsync(GenericChangedEntry<ApplicationUser> entry, DateTime now)
    {
        if (entry.EntryState == EntryState.Deleted && (entry.NewEntry ?? entry.OldEntry) is { } deletedUser)
        {
            await stateService.DeleteAsync(deletedUser.Id);
        }
        else if (IsUnlock(entry, now))
        {
            using var userNameResolver = userNameResolverFactory.Create();
            await lockoutService.RecordUnlockAsync(entry.NewEntry, userNameResolver.Value.GetCurrentUserName(), now);
        }
    }

    protected static bool IsUnlock(GenericChangedEntry<ApplicationUser> entry, DateTime now)
    {
        return entry.EntryState == EntryState.Modified
            && entry.OldEntry != null
            && entry.NewEntry != null
            && InactivityEvaluator.IsLocked(entry.OldEntry, now)
            && !InactivityEvaluator.IsLocked(entry.NewEntry, now);
    }
}
