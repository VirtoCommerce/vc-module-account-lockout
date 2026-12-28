using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.AccountLockout.Core.Models;

public class InactiveUserSearchCriteria : SearchCriteriaBase
{
    public string StoreId { get; set; }

    public string UserType { get; set; }

    public int? LockWithinDays { get; set; }
}
