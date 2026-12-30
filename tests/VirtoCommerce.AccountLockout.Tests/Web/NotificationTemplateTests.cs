using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using VirtoCommerce.AccountLockout.Core.Notifications;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Model.Search;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.LiquidRenderer;
using VirtoCommerce.Platform.Core.Common;
using Xunit;

namespace VirtoCommerce.AccountLockout.Tests.Web;

[Trait("Category", "Unit")]
public class NotificationTemplateTests
{
    private static readonly string TemplatesFolder = Path.Combine(AppContext.BaseDirectory, "NotificationTemplates");

    [Theory]
    [InlineData(typeof(StaffInactivityWarningEmailNotification))]
    [InlineData(typeof(CustomerInactivityWarningEmailNotification))]
    public async Task RenderAsync_Should_SayAccountWillBeLocked_When_WillLock(Type notificationType)
    {
        // Arrange
        var notification = CreateNotification(notificationType);
        notification.WillLock = true;

        // Act
        var (subject, body) = await RenderAsync(notification);

        // Assert
        Assert.Contains("will be locked for inactivity", subject);
        Assert.Contains("Your account will be locked in 7 day(s)", body);
        Assert.DoesNotContain("not locked automatically", body);
        AssertRendered(subject, body);
    }

    [Theory]
    [InlineData(typeof(StaffInactivityWarningEmailNotification))]
    [InlineData(typeof(CustomerInactivityWarningEmailNotification))]
    public async Task RenderAsync_Should_SayAccountIsNotLockedAutomatically_When_NotWillLock(Type notificationType)
    {
        // Arrange
        var notification = CreateNotification(notificationType);
        notification.WillLock = false;

        // Act
        var (subject, body) = await RenderAsync(notification);

        // Assert
        Assert.Contains("is inactive", subject);
        Assert.Contains("it is not locked automatically", body);
        Assert.DoesNotContain("Your account will be locked", body);
        AssertRendered(subject, body);
    }

    [Fact]
    public async Task RenderAsync_Should_NameContactEmail_When_LockedCustomerHasContactEmail()
    {
        // Arrange
        var notification = CreateNotification(typeof(CustomerInactivityLockedEmailNotification));

        // Act
        var (subject, body) = await RenderAsync(notification);

        // Assert
        Assert.Contains("To unlock it, write to shop@store.", body);
        AssertRendered(subject, body);
    }

    [Fact]
    public async Task RenderAsync_Should_ReferToStore_When_LockedCustomerHasNoContactEmail()
    {
        // Arrange
        var notification = CreateNotification(typeof(CustomerInactivityLockedEmailNotification));
        notification.ContactEmail = null;

        // Act
        var (subject, body) = await RenderAsync(notification);

        // Assert
        Assert.Contains("To unlock it, contact the store.", body);
        AssertRendered(subject, body);
    }

    [Fact]
    public async Task RenderAsync_Should_ReferToAdministrator_When_StaffIsLocked()
    {
        // Arrange
        var notification = CreateNotification(typeof(StaffInactivityLockedEmailNotification));

        // Act
        var (subject, body) = await RenderAsync(notification);

        // Assert
        Assert.Contains("Contact your administrator to unlock it.", body);
        AssertRendered(subject, body);
    }

    private static InactivityEmailNotification CreateNotification(Type notificationType)
    {
        var notification = (InactivityEmailNotification)Activator.CreateInstance(notificationType);
        notification.UserName = "jsmith";
        notification.DaysLeft = 7;
        notification.LockDate = new DateTime(2027, 1, 15, 0, 0, 0, DateTimeKind.Utc);
        notification.StoreName = "B2B";
        notification.StoreUrl = "https://store";
        notification.ContactEmail = "shop@store";

        return notification;
    }

    private static void AssertRendered(string subject, string body)
    {
        Assert.False(string.IsNullOrWhiteSpace(subject));
        Assert.Contains("Hello jsmith,", body);
        Assert.DoesNotContain("{{", subject + body);
        Assert.DoesNotContain("{%", subject + body);
    }

    private static async Task<(string Subject, string Body)> RenderAsync(InactivityEmailNotification notification)
    {
        if (!AbstractTypeFactory<NotificationScriptObject>.AllTypeInfos.Any())
        {
            AbstractTypeFactory<NotificationScriptObject>.RegisterType<NotificationScriptObject>().WithFactory(() => new NotificationScriptObject(null, null));
        }

        var renderer = new LiquidTemplateRenderer(Options.Create(new LiquidRenderOptions()), () => null, new NoLayouts());

        var subject = await renderer.RenderAsync(new NotificationRenderContext
        {
            Template = await File.ReadAllTextAsync(Path.Combine(TemplatesFolder, $"{notification.Type}_subject.txt")),
            Model = notification,
        });
        var body = await renderer.RenderAsync(new NotificationRenderContext
        {
            Template = await File.ReadAllTextAsync(Path.Combine(TemplatesFolder, $"{notification.Type}_body.html")),
            Model = notification,
        });

        return (subject, body);
    }

    private sealed class NoLayouts : INotificationLayoutSearchService
    {
        public Task<NotificationLayoutSearchResult> SearchAsync(NotificationLayoutSearchCriteria criteria, bool clone = true)
        {
            return Task.FromResult(new NotificationLayoutSearchResult());
        }
    }
}
