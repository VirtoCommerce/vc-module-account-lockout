using System;

namespace VirtoCommerce.AccountLockout.Core.Models;

public class InactiveUser
{
    public string UserId { get; set; }

    public string UserName { get; set; }

    public string Email { get; set; }

    public string StoreId { get; set; }

    public string UserType { get; set; }

    public DateTime? LastLoginDate { get; set; }

    public DateTime InactiveSince { get; set; }

    public DateTime? ExpectedLockDate { get; set; }

    public DateTime? LockedDate { get; set; }

    public int? WarningDay { get; set; }

    public InactivityLockoutMode? Mode { get; set; }
}
