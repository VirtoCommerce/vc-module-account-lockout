using System.Collections.Generic;
using VirtoCommerce.Platform.Core.Settings;

namespace VirtoCommerce.AccountLockout.Core;

public static class ModuleConstants
{
    public static class Security
    {
        public static class Permissions
        {
            public const string Access = "account-lockout:access";
            public const string Read = "account-lockout:read";

            public static string[] AllPermissions { get; } =
            [
                Access,
                Read,
            ];
        }
    }

    public static class Reasons
    {
        public const string Inactivity = "Inactivity";
    }

    public static class SkipReasons
    {
        public const string LockoutDisabled = "LockoutDisabled";
        public const string LockRejected = "LockRejected";
    }

    public static class Settings
    {
        public static class General
        {
            public const string GroupName = "Account Lockout|General";

            public const string DefaultJobCron = "0 0 * * *";

            public static SettingDescriptor JobEnabled { get; } = new()
            {
                Name = "AccountLockout.JobEnabled",
                GroupName = GroupName,
                ValueType = SettingValueType.Boolean,
                DefaultValue = true,
            };

            public static SettingDescriptor JobCron { get; } = new()
            {
                Name = "AccountLockout.JobCron",
                GroupName = GroupName,
                ValueType = SettingValueType.Cron,
                DefaultValue = DefaultJobCron,
            };

            public static IEnumerable<SettingDescriptor> AllGeneralSettings
            {
                get
                {
                    yield return JobEnabled;
                    yield return JobCron;
                }
            }
        }

        public static class Inactivity
        {
            public const string GroupName = "Account Lockout|Inactivity";

            public const string Prefix = "AccountLockout.Inactivity";

            public const string DefaultPolicyName = "DefaultPolicy";

            public const string NoWarnings = "none";

            public const string DefaultWarningDays = "7,1";

            public const int DefaultDaysUntilLock = 365;

            public const int StaffDaysUntilLock = 90;

            public static string ModeName(string userType) => $"{Prefix}.{userType}.Mode";

            public static string DaysUntilLockName(string userType) => $"{Prefix}.{userType}.DaysUntilLock";

            public static string WarningDaysName(string userType) => $"{Prefix}.{userType}.WarningDays";

            public static string StoreModeName(string userType) => $"{Prefix}.Store.{userType}.Mode";

            public static string StoreDaysUntilLockName(string userType) => $"{Prefix}.Store.{userType}.DaysUntilLock";

            public static string StoreWarningDaysName(string userType) => $"{Prefix}.Store.{userType}.WarningDays";
        }
    }
}
