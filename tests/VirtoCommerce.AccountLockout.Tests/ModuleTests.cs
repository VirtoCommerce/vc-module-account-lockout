using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using VirtoCommerce.AccountLockout.Core.Events;
using VirtoCommerce.AccountLockout.Data.Repositories;
using VirtoCommerce.AccountLockout.Web;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.TemplateLoader.FileSystem;
using VirtoCommerce.Platform.Core;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Modularity;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Security.Events;
using VirtoCommerce.Platform.Core.Settings;
using VirtoCommerce.StoreModule.Core.Model;
using VirtoCommerce.StoreModule.Core.Services;
using Xunit;
using static VirtoCommerce.AccountLockout.Core.ModuleConstants.Settings;

namespace VirtoCommerce.AccountLockout.Tests;

[Trait("Category", "Unit")]
public sealed class ModuleTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly Mock<ISettingsManager> _settingsManager = new();
    private readonly Mock<IEventHandlerRegistrar> _eventHandlerRegistrar = new();
    private readonly List<string> _registeredSettings = [];
    private readonly List<string> _storeSettings = [];

    public ModuleTests()
    {
        _connection.Open();

        _settingsManager
            .Setup(x => x.RegisterSettings(It.IsAny<IEnumerable<SettingDescriptor>>(), It.IsAny<string>()))
            .Callback((IEnumerable<SettingDescriptor> settings, string _) => _registeredSettings.AddRange(settings.Select(x => x.Name)));
        _settingsManager
            .Setup(x => x.RegisterSettingsForType(It.IsAny<IEnumerable<SettingDescriptor>>(), nameof(Store)))
            .Callback((IEnumerable<SettingDescriptor> settings, string _) => _storeSettings.AddRange(settings.Select(x => x.Name)));
        _settingsManager
            .Setup(x => x.GetObjectSettingAsync(PlatformConstants.Settings.Security.SecurityAccountTypes.Name, null, null))
            .ReturnsAsync(new ObjectSettingEntry { AllowedValues = ["Customer", "Vendor"] });
    }

    public void Dispose()
    {
        _connection.Dispose();
    }

    [Fact]
    public void PostInitialize_Should_RegisterEveryStoreSetting_When_ItIsAssignedToStore()
    {
        // Act
        StartModule();

        // Assert
        Assert.NotEmpty(_storeSettings);
        Assert.Empty(_storeSettings.Except(_registeredSettings));
    }

    [Fact]
    public void PostInitialize_Should_RegisterPolicySettings_When_UserTypeIsAddedToPlatform()
    {
        // Act
        StartModule();

        // Assert
        Assert.Contains(General.JobCron.Name, _registeredSettings);
        Assert.Contains(Inactivity.ModeName("Vendor"), _registeredSettings);
        Assert.Contains(Inactivity.StoreModeName("Vendor"), _storeSettings);
        Assert.Equal(_registeredSettings.Count, _registeredSettings.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void PostInitialize_Should_RegisterEventHandlers_When_ModuleStarts()
    {
        // Act
        StartModule();

        // Assert
        _eventHandlerRegistrar.Verify(x => x.RegisterEventHandler(It.IsAny<IEventHandler<UserChangedEvent>>()), Times.Once);
        _eventHandlerRegistrar.Verify(x => x.RegisterEventHandler(It.IsAny<IEventHandler<UserInactivityWarnedEvent>>()), Times.Once);
        _eventHandlerRegistrar.Verify(x => x.RegisterEventHandler(It.IsAny<IEventHandler<UserLockedForInactivityEvent>>()), Times.Once);
    }

    [Fact]
    public void Initialize_Should_TakeScheduleOfRemovedPlatformJob_When_ItWasEnabled()
    {
        // Arrange
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
        {
            ["IdentityOptions:Lockout:AutoAccountsLockoutJobEnabled"] = "true",
            ["IdentityOptions:Lockout:CronAutoAccountsLockoutJob"] = "0 3 * * *",
        }).Build();

        try
        {
            // Act
            StartModule(configuration);

            // Assert
            Assert.Equal("0 3 * * *", General.JobCron.DefaultValue);
        }
        finally
        {
            General.JobCron.DefaultValue = General.DefaultJobCron;
        }
    }

    [Fact]
    public void Initialize_Should_TakeScheduleOfRemovedPlatformJob_When_ItsSwitchIsNotSet()
    {
        // Arrange
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
        {
            ["IdentityOptions:Lockout:CronAutoAccountsLockoutJob"] = "0 3 * * *",
        }).Build();

        try
        {
            // Act
            StartModule(configuration);

            // Assert
            Assert.Equal("0 3 * * *", General.JobCron.DefaultValue);
        }
        finally
        {
            General.JobCron.DefaultValue = General.DefaultJobCron;
        }
    }

    [Fact]
    public void Initialize_Should_KeepDefaultSchedule_When_RemovedPlatformJobWasDisabled()
    {
        // Arrange
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
        {
            ["IdentityOptions:Lockout:AutoAccountsLockoutJobEnabled"] = "false",
            ["IdentityOptions:Lockout:CronAutoAccountsLockoutJob"] = "0 3 * * *",
        }).Build();

        // Act
        StartModule(configuration);

        // Assert
        Assert.Equal(General.DefaultJobCron, General.JobCron.DefaultValue);
    }

    private void StartModule(IConfiguration configuration = null)
    {
        var module = new Module
        {
            ModuleInfo = new ManifestModuleInfo { FullPhysicalPath = Path.GetTempPath() }.LoadFromManifest(new ModuleManifest
            {
                Id = "VirtoCommerce.AccountLockout",
                Version = "3.1000.0",
                PlatformVersion = "3.1124.0",
            }),
            Configuration = configuration ?? new ConfigurationBuilder().Build(),
        };

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOptions();
        services.AddSingleton<IConfiguration>(module.Configuration);
        services.AddFileSystemTemplateLoader();
        services.AddSingleton(typeof(IScopedFactory<>), typeof(ScopedFactory<>));
        services.AddSingleton(_settingsManager.Object);
        services.AddSingleton(_eventHandlerRegistrar.Object);
        services.AddSingleton(Mock.Of<IPermissionsRegistrar>());
        services.AddSingleton(Mock.Of<IEventPublisher>());
        services.AddSingleton(Mock.Of<INotificationSearchService>());
        services.AddSingleton(Mock.Of<INotificationSender>());
        services.AddSingleton(Mock.Of<IStoreService>());
        services.AddSingleton<INotificationRegistrar, TestNotificationRegistrar>();
        module.Initialize(services);

        services.RemoveAll<DbContextOptions<AccountLockoutDbContext>>();
        services.AddSingleton(new DbContextOptionsBuilder<AccountLockoutDbContext>()
            .UseSqlite(_connection)
            .ConfigureWarnings(x => x.Ignore(RelationalEventId.PendingModelChangesWarning))
            .Options);

        using var serviceProvider = services.BuildServiceProvider();
        module.PostInitialize(new ApplicationBuilder(serviceProvider));
    }

    private sealed class TestNotificationRegistrar(IServiceProvider serviceProvider) : INotificationRegistrar
    {
        public IEnumerable<Notification> AllRegisteredNotifications => [];

        public NotificationBuilder Notification<TNotification>()
            where TNotification : Notification
        {
            return new NotificationBuilder(serviceProvider, typeof(TNotification));
        }

        public NotificationBuilder RegisterNotification<TNotification>(Func<Notification> factory = null)
            where TNotification : Notification
        {
            return new NotificationBuilder(serviceProvider, typeof(TNotification), factory);
        }

        public NotificationBuilder OverrideNotificationType<TOldNotificationType, TNewNotificationType>(Func<Notification> factory = null)
            where TOldNotificationType : Notification
            where TNewNotificationType : Notification
        {
            return new NotificationBuilder(serviceProvider, typeof(TNewNotificationType), factory);
        }
    }
}
