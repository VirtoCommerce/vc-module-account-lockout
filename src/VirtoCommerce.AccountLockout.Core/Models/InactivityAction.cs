namespace VirtoCommerce.AccountLockout.Core.Models;

public enum InactivityAction
{
    None,
    Warn,
    Lock,
    Skip,
    ReconcileLock,
}
