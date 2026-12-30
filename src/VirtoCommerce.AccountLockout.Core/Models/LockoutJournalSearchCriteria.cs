using System;
using System.Collections.Generic;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.AccountLockout.Core.Models;

public class LockoutJournalSearchCriteria : SearchCriteriaBase
{
    public string UserId { get; set; }

    public string StoreId { get; set; }

    public string UserType { get; set; }

    public IList<LockoutJournalEventType> EventTypes { get; set; }

    public DateTime? StartDate { get; set; }

    public DateTime? EndDate { get; set; }
}
