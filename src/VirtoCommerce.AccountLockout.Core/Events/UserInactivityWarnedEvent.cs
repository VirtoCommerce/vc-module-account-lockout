namespace VirtoCommerce.AccountLockout.Core.Events;

public class UserInactivityWarnedEvent : InactivityLockoutEvent
{
    public int WarningDay { get; set; }

    public int DaysLeft { get; set; }
}
