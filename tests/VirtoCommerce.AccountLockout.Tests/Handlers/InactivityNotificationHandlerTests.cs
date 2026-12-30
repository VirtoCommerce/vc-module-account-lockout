using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VirtoCommerce.AccountLockout.Core.Events;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Notifications;
using VirtoCommerce.AccountLockout.Data.Handlers;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Model.Search;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.StoreModule.Core.Model;
using VirtoCommerce.StoreModule.Core.Services;
using Xunit;
using static VirtoCommerce.AccountLockout.Tests.TestData;

namespace VirtoCommerce.AccountLockout.Tests.Handlers;

[Trait("Category", "Unit")]
public class InactivityNotificationHandlerTests
{
    private const string StoreId = "B2B-store";

    private readonly Mock<INotificationSearchService> _notificationSearchService = new();
    private readonly Mock<INotificationSender> _notificationSender = new();
    private readonly Mock<IStoreService> _storeService = new();
    private readonly List<Notification> _sent = [];

    public InactivityNotificationHandlerTests()
    {
        Notification[] notifications =
        [
            new StaffInactivityWarningEmailNotification(),
            new StaffInactivityLockedEmailNotification(),
            new CustomerInactivityWarningEmailNotification(),
            new CustomerInactivityLockedEmailNotification(),
        ];

        _notificationSearchService
            .Setup(x => x.SearchNotificationsAsync(It.IsAny<NotificationSearchCriteria>()))
            .ReturnsAsync((NotificationSearchCriteria criteria) =>
            {
                var notification = notifications.Single(x => x.GetType().Name == criteria.NotificationType);
                notification.TenantIdentity = criteria.TenantId == null ? TenantIdentity.Empty : new TenantIdentity(criteria.TenantId, criteria.TenantType);

                return new NotificationSearchResult { TotalCount = 1, Results = [notification] };
            });
        _notificationSender
            .Setup(x => x.ScheduleSendNotificationAsync(It.IsAny<Notification>()))
            .Callback((Notification notification) => _sent.Add(notification))
            .Returns(Task.CompletedTask);
        _storeService
            .Setup(x => x.GetAsync(It.IsAny<IList<string>>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync((IList<string> ids, string _, bool _) => ids.Contains(StoreId)
                ? [new Store { Id = StoreId, Name = "B2B", Url = "http://store", SecureUrl = "https://store", AdminEmail = "admin@store", Email = "shop@store", EmailName = "B2B shop", DefaultLanguage = "de-DE" }]
                : []);
    }

    [Fact]
    public async Task Handle_Should_SendStaffWarning_When_UserHasNoStore()
    {
        // Act
        await CreateHandler().Handle(new UserInactivityWarnedEvent { User = User(83), LockDate = Now.AddDays(7), DaysLeft = 7 });

        // Assert
        var notification = Assert.IsType<StaffInactivityWarningEmailNotification>(Assert.Single(_sent));
        Assert.Equal("user@example.com", notification.To);
        Assert.Equal(7, notification.DaysLeft);
        Assert.Equal(Now.AddDays(7), notification.LockDate);
        Assert.Null(notification.StoreName);
        Assert.True(notification.WillLock);
    }

    [Fact]
    public async Task Handle_Should_SendWarningWithoutLock_When_ModeIsNotifyOnly()
    {
        // Act
        await CreateHandler().Handle(new UserInactivityWarnedEvent { User = User(83), Policy = Policy(InactivityLockoutMode.NotifyOnly), LockDate = Now.AddDays(7), DaysLeft = 7 });

        // Assert
        var notification = Assert.IsType<StaffInactivityWarningEmailNotification>(Assert.Single(_sent));
        Assert.False(notification.WillLock);
    }

    [Fact]
    public async Task Handle_Should_SendCustomerWarningOfStore_When_UserHasStore()
    {
        // Act
        await CreateHandler().Handle(new UserInactivityWarnedEvent { User = StoreUser(StoreId), LockDate = Now.AddDays(1), DaysLeft = 1 });

        // Assert
        var notification = Assert.IsType<CustomerInactivityWarningEmailNotification>(Assert.Single(_sent));
        Assert.Equal(StoreId, notification.TenantIdentity.Id);
        Assert.Equal("B2B", notification.StoreName);
        Assert.Equal("https://store", notification.StoreUrl);
        Assert.Equal("admin@store", notification.ContactEmail);
        Assert.Equal("de-DE", notification.LanguageCode);
        Assert.Equal("\"B2B shop\" <shop@store>", notification.From);
    }

    [Fact]
    public async Task Handle_Should_SendLockedNoticeByStore_When_UserIsLocked()
    {
        // Act
        await CreateHandler().Handle(new UserLockedForInactivityEvent { User = User(400), LockDate = Now });
        await CreateHandler().Handle(new UserLockedForInactivityEvent { User = StoreUser(StoreId), LockDate = Now });

        // Assert
        Assert.Collection(_sent,
            x => Assert.IsType<StaffInactivityLockedEmailNotification>(x),
            x => Assert.IsType<CustomerInactivityLockedEmailNotification>(x));
    }

    [Fact]
    public async Task Handle_Should_UseStaffTemplate_When_StoreIsNotFound()
    {
        // Act
        await CreateHandler().Handle(new UserLockedForInactivityEvent { User = StoreUser("deleted-store"), LockDate = Now });

        // Assert
        Assert.IsType<StaffInactivityLockedEmailNotification>(Assert.Single(_sent));
    }

    [Fact]
    public async Task Handle_Should_SendNothing_When_UserHasNoEmail()
    {
        // Act
        await CreateHandler().Handle(new UserLockedForInactivityEvent { User = User(400, email: null), LockDate = Now });

        // Assert
        Assert.Empty(_sent);
    }

    private static ApplicationUser StoreUser(string storeId)
    {
        var user = User(400);
        user.StoreId = storeId;

        return user;
    }

    private InactivityNotificationHandler CreateHandler()
    {
        return new InactivityNotificationHandler(_notificationSearchService.Object, _notificationSender.Object, _storeService.Object, NullLogger<InactivityNotificationHandler>.Instance);
    }
}
