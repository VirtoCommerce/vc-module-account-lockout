using System;

namespace VirtoCommerce.AccountLockout.Core.Models;

public class InactivityDecision
{
    public InactivityAction Action { get; set; }

    public bool ClearWarning { get; set; }

    public bool ClearSkipReason { get; set; }

    public int? PreviousWarningDay { get; set; }

    public DateTime? PreviousWarningDate { get; set; }

    public int WarningDay { get; set; }

    public int DaysLeft { get; set; }

    public DateTime InactiveSince { get; set; }

    public DateTime LockDate { get; set; }
}
