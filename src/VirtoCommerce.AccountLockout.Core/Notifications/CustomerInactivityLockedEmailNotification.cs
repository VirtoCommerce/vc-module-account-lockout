namespace VirtoCommerce.AccountLockout.Core.Notifications;

public class CustomerInactivityLockedEmailNotification : InactivityEmailNotification
{
    public CustomerInactivityLockedEmailNotification()
        : base(nameof(CustomerInactivityLockedEmailNotification))
    {
    }
}
