using System;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.AccountLockout.Core.Models;

public class LockoutJournalEntry : Entity
{
    public string UserId { get; set; }

    public string StoreId { get; set; }

    public string UserType { get; set; }

    public LockoutJournalEventType EventType { get; set; }

    public string Reason { get; set; }

    public DateTime EventDate { get; set; }

    public DateTime? InactiveSince { get; set; }

    public int? PolicyDays { get; set; }

    public string Initiator { get; set; }

    public string Details { get; set; }
}
