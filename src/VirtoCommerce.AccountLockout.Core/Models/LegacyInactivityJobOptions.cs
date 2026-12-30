namespace VirtoCommerce.AccountLockout.Core.Models;

public class LegacyInactivityJobOptions
{
    public const string SectionName = "IdentityOptions:Lockout";

    public bool? AutoAccountsLockoutJobEnabled { get; set; }

    public string CronAutoAccountsLockoutJob { get; set; } = ModuleConstants.Settings.General.DefaultJobCron;
}
