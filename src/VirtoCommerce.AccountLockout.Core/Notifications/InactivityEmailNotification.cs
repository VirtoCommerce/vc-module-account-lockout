using System;
using VirtoCommerce.NotificationsModule.Core.Model;

namespace VirtoCommerce.AccountLockout.Core.Notifications;

public abstract class InactivityEmailNotification : EmailNotification
{
    protected InactivityEmailNotification(string type)
        : base(type)
    {
    }

    public string UserName { get; set; }

    public bool WillLock { get; set; }

    public int DaysLeft { get; set; }

    public DateTime LockDate { get; set; }

    public string StoreName { get; set; }

    public string StoreUrl { get; set; }

    public string ContactEmail { get; set; }
}
