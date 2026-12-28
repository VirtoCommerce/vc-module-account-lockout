namespace VirtoCommerce.AccountLockout.Core.Notifications;

public class StaffInactivityLockedEmailNotification : InactivityEmailNotification
{
    public StaffInactivityLockedEmailNotification()
        : base(nameof(StaffInactivityLockedEmailNotification))
    {
    }
}
