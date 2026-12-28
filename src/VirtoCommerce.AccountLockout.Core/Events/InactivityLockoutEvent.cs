using System;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Security;

namespace VirtoCommerce.AccountLockout.Core.Events;

public abstract class InactivityLockoutEvent : DomainEvent
{
    public ApplicationUser User { get; set; }

    public InactivityPolicy Policy { get; set; }

    public DateTime InactiveSince { get; set; }

    public DateTime LockDate { get; set; }
}
