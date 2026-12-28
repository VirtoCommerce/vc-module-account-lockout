namespace VirtoCommerce.AccountLockout.Core.Notifications;

public class StaffInactivityWarningEmailNotification : InactivityEmailNotification
{
    public StaffInactivityWarningEmailNotification()
        : base(nameof(StaffInactivityWarningEmailNotification))
    {
    }
}
