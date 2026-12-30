namespace VirtoCommerce.AccountLockout.Core.Models;

public enum LockoutJournalEventType
{
    WarningSent,
    Locked,
    Unlocked,
    Skipped,
}
