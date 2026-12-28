using System;

namespace VirtoCommerce.AccountLockout.Core.Models;

public class UserInactivityState
{
    public string UserId { get; set; }

    public int? WarningDay { get; set; }

    public DateTime? WarningDate { get; set; }

    public DateTime? LockedDate { get; set; }

    public DateTime? UnlockedDate { get; set; }

    public string SkipReason { get; set; }
}
