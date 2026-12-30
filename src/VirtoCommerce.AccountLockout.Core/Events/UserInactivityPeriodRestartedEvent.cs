using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Security;

namespace VirtoCommerce.AccountLockout.Core.Events;

public class UserInactivityPeriodRestartedEvent : DomainEvent
{
    public ApplicationUser User { get; set; }

    public string Initiator { get; set; }
}
