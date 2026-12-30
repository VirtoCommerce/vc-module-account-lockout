using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using VirtoCommerce.AccountLockout.Core.Events;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Notifications;
using VirtoCommerce.NotificationsModule.Core.Extensions;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.GenericCrud;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.StoreModule.Core.Model;
using VirtoCommerce.StoreModule.Core.Services;

namespace VirtoCommerce.AccountLockout.Data.Handlers;

public class InactivityNotificationHandler(
    INotificationSearchService notificationSearchService,
    INotificationSender notificationSender,
    IStoreService storeService,
    ILogger<InactivityNotificationHandler> logger)
    : IEventHandler<UserInactivityWarnedEvent>, IEventHandler<UserLockedForInactivityEvent>
{
    public virtual async Task Handle(UserInactivityWarnedEvent message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var store = await GetStoreAsync(message.User);

        InactivityEmailNotification notification = store != null
            ? await notificationSearchService.GetNotificationAsync<CustomerInactivityWarningEmailNotification>(new TenantIdentity(store.Id, nameof(Store)))
            : await notificationSearchService.GetNotificationAsync<StaffInactivityWarningEmailNotification>();

        await SendAsync(notification, message, store, message.DaysLeft);
    }

    public virtual async Task Handle(UserLockedForInactivityEvent message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var store = await GetStoreAsync(message.User);

        InactivityEmailNotification notification = store != null
            ? await notificationSearchService.GetNotificationAsync<CustomerInactivityLockedEmailNotification>(new TenantIdentity(store.Id, nameof(Store)))
            : await notificationSearchService.GetNotificationAsync<StaffInactivityLockedEmailNotification>();

        await SendAsync(notification, message, store, daysLeft: 0);
    }

    protected virtual async Task SendAsync(InactivityEmailNotification notification, InactivityLockoutEvent message, Store store, int daysLeft)
    {
        var user = message.User;

        if (notification == null || string.IsNullOrEmpty(user?.Email))
        {
            return;
        }

        notification.To = user.Email;
        notification.UserName = user.UserName;
        notification.WillLock = message.Policy?.Mode != InactivityLockoutMode.NotifyOnly;
        notification.DaysLeft = daysLeft;
        notification.LockDate = message.LockDate;
        ApplyStore(notification, store);

        await notificationSender.ScheduleSendNotificationAsync(notification);
    }

    protected virtual void ApplyStore(InactivityEmailNotification notification, Store store)
    {
        if (store == null)
        {
            return;
        }

        notification.From = store.EmailWithName ?? notification.From;
        notification.StoreName = store.Name;
        notification.StoreUrl = store.SecureUrl ?? store.Url;
        notification.ContactEmail = store.AdminEmail ?? store.Email;
        notification.LanguageCode = store.DefaultLanguage;
    }

    protected virtual async Task<Store> GetStoreAsync(ApplicationUser user)
    {
        if (string.IsNullOrEmpty(user?.StoreId))
        {
            return null;
        }

        var store = await storeService.GetNoCloneAsync(user.StoreId);

        if (store == null)
        {
            logger.LogWarning("Account lockout: store {StoreId} of user {UserId} is not found; the staff templates are used", user.StoreId, user.Id);
        }

        return store;
    }
}
