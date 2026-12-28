namespace VirtoCommerce.AccountLockout.Core.Notifications;

public class CustomerInactivityWarningEmailNotification : InactivityEmailNotification
{
    public CustomerInactivityWarningEmailNotification()
        : base(nameof(CustomerInactivityWarningEmailNotification))
    {
    }
}
