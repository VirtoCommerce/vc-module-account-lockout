using System;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using VirtoCommerce.AccountLockout.Core;
using VirtoCommerce.AccountLockout.Core.Events;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Notifications;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.AccountLockout.Data.Handlers;
using VirtoCommerce.AccountLockout.Data.Jobs;
using VirtoCommerce.AccountLockout.Data.MySql;
using VirtoCommerce.AccountLockout.Data.PostgreSql;
using VirtoCommerce.AccountLockout.Data.Repositories;
using VirtoCommerce.AccountLockout.Data.Services;
using VirtoCommerce.AccountLockout.Data.SqlServer;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.TemplateLoader.FileSystem;
using VirtoCommerce.Platform.Core;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Jobs;
using VirtoCommerce.Platform.Core.Modularity;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Security.Events;
using VirtoCommerce.Platform.Core.Settings;
using VirtoCommerce.Platform.Data.MySql.Extensions;
using VirtoCommerce.Platform.Data.PostgreSql.Extensions;
using VirtoCommerce.Platform.Data.SqlServer.Extensions;
using VirtoCommerce.StoreModule.Core.Model;
using static VirtoCommerce.AccountLockout.Core.ModuleConstants.Settings;

namespace VirtoCommerce.AccountLockout.Web;

public class Module : IModule, IHasConfiguration
{
    public ManifestModuleInfo ModuleInfo { get; set; }
    public IConfiguration Configuration { get; set; }

    public void Initialize(IServiceCollection serviceCollection)
    {
        serviceCollection.AddDbContext<AccountLockoutDbContext>(options =>
        {
            var databaseProvider = Configuration.GetValue("DatabaseProvider", "SqlServer");
            var connectionString = Configuration.GetConnectionString(ModuleInfo.Id) ?? Configuration.GetConnectionString("VirtoCommerce");

            switch (databaseProvider)
            {
                case "MySql":
                    options.UseMySqlDatabase(connectionString, typeof(MySqlDataAssemblyMarker), Configuration);
                    break;
                case "PostgreSql":
                    options.UsePostgreSqlDatabase(connectionString, typeof(PostgreSqlDataAssemblyMarker), Configuration);
                    break;
                default:
                    options.UseSqlServerDatabase(connectionString, typeof(SqlServerDataAssemblyMarker), Configuration);
                    break;
            }
        });

        serviceCollection.AddTransient<IAccountLockoutRepository, AccountLockoutRepository>();
        serviceCollection.AddTransient<Func<IAccountLockoutRepository>>(provider => () => provider.CreateScope().ServiceProvider.GetRequiredService<IAccountLockoutRepository>());

        ApplyLegacyJobSchedule();

        serviceCollection.TryAddSingleton(TimeProvider.System);

        serviceCollection.AddSingleton<InactivityPolicySettings>();
        serviceCollection.AddSingleton<IInactivityPolicySettings>(provider => provider.GetRequiredService<InactivityPolicySettings>());
        serviceCollection.AddTransient<IInactivityPolicyResolver, InactivityPolicyResolver>();
        serviceCollection.AddTransient<IUserInactivityStateService, UserInactivityStateService>();
        serviceCollection.AddTransient<ILockoutJournalService, LockoutJournalService>();
        serviceCollection.AddTransient<ILockoutJournalSearchService, LockoutJournalSearchService>();
        serviceCollection.AddTransient<ILockedUserSearchService, LockedUserSearchService>();
        serviceCollection.AddTransient<IUpcomingLockSearchService, UpcomingLockSearchService>();
        serviceCollection.AddTransient<IInactivityLockoutService, InactivityLockoutService>();
        serviceCollection.AddTransient<ILockoutRule, InactivityLockoutRule>();

        serviceCollection.AddTransient<PlatformUserChangedEventHandler>();
        serviceCollection.AddTransient<InactivityNotificationHandler>();

        serviceCollection.AddRecurringJob<AccountLockoutJob, AccountLockoutJobPayload>(schedule => schedule
            .WithId("AccountLockout.Job")
            .FromSettings(General.JobEnabled, General.JobCron));
    }

    public void PostInitialize(IApplicationBuilder appBuilder)
    {
        var serviceProvider = appBuilder.ApplicationServices;

        // Register settings
        var settingsManager = serviceProvider.GetRequiredService<ISettingsManager>();
        settingsManager.RegisterSettings(General.AllGeneralSettings, ModuleInfo.Id);

        var policySettings = serviceProvider.GetRequiredService<IInactivityPolicySettings>();
        policySettings.Initialize(GetUserTypes(serviceProvider, settingsManager));
        settingsManager.RegisterSettings(policySettings.GlobalSettings, ModuleInfo.Id);
        settingsManager.RegisterSettings(policySettings.StoreSettings, ModuleInfo.Id);
        settingsManager.RegisterSettingsForType(policySettings.StoreSettings, nameof(Store));

        // Register permissions
        var permissionsRegistrar = serviceProvider.GetRequiredService<IPermissionsRegistrar>();
        permissionsRegistrar.RegisterPermissions(ModuleInfo.Id, "Account Lockout", ModuleConstants.Security.Permissions.AllPermissions);

        // Register notifications
        var notificationRegistrar = serviceProvider.GetRequiredService<INotificationRegistrar>();
        var templatesPath = Path.Combine(ModuleInfo.FullPhysicalPath, "NotificationTemplates");
        notificationRegistrar.RegisterNotification<StaffInactivityWarningEmailNotification>().WithTemplatesFromPath(templatesPath);
        notificationRegistrar.RegisterNotification<StaffInactivityLockedEmailNotification>().WithTemplatesFromPath(templatesPath);
        notificationRegistrar.RegisterNotification<CustomerInactivityWarningEmailNotification>().WithTemplatesFromPath(templatesPath);
        notificationRegistrar.RegisterNotification<CustomerInactivityLockedEmailNotification>().WithTemplatesFromPath(templatesPath);

        // Register event handlers
        appBuilder.RegisterEventHandler<UserChangedEvent, PlatformUserChangedEventHandler>();
        appBuilder.RegisterEventHandler<UserInactivityWarnedEvent, InactivityNotificationHandler>();
        appBuilder.RegisterEventHandler<UserLockedForInactivityEvent, InactivityNotificationHandler>();

        // Apply migrations
        using var serviceScope = serviceProvider.CreateScope();
        using var dbContext = serviceScope.ServiceProvider.GetRequiredService<AccountLockoutDbContext>();
        dbContext.Database.Migrate();
    }

    public void Uninstall()
    {
        // Nothing to do here
    }

    private void ApplyLegacyJobSchedule()
    {
        var options = Configuration.GetSection(LegacyInactivityJobOptions.SectionName).Get<LegacyInactivityJobOptions>() ?? new LegacyInactivityJobOptions();

        if (options.AutoAccountsLockoutJobEnabled && !string.IsNullOrWhiteSpace(options.CronAutoAccountsLockoutJob))
        {
            General.JobCron.DefaultValue = options.CronAutoAccountsLockoutJob;
        }
    }

    private static string[] GetUserTypes(IServiceProvider serviceProvider, ISettingsManager settingsManager)
    {
        var userTypes = Enum.GetNames<UserType>().ToList();

        try
        {
            var accountTypes = settingsManager.GetObjectSettingAsync(PlatformConstants.Settings.Security.SecurityAccountTypes.Name).GetAwaiter().GetResult();
            userTypes.AddRange(accountTypes?.AllowedValues?.Select(x => x?.ToString()) ?? []);
        }
        catch (Exception ex)
        {
            serviceProvider.GetRequiredService<ILogger<Module>>()
                .LogError(ex, "Account lockout: the account types cannot be read; only the built-in user types get policy settings");
        }

        return userTypes
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
