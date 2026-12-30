using System;
using System.ComponentModel.DataAnnotations;
using VirtoCommerce.AccountLockout.Core.Models;

namespace VirtoCommerce.AccountLockout.Data.Models;

public class UserInactivityStateEntity
{
    [Key]
    [StringLength(128)]
    public string UserId { get; set; }

    public int? WarningDay { get; set; }

    public DateTime? WarningDate { get; set; }

    public DateTime? LockedDate { get; set; }

    public DateTime? UnlockedDate { get; set; }

    [StringLength(64)]
    public string SkipReason { get; set; }

    public virtual UserInactivityState ToModel(UserInactivityState model)
    {
        ArgumentNullException.ThrowIfNull(model);

        model.UserId = UserId;
        model.WarningDay = WarningDay;
        model.WarningDate = WarningDate;
        model.LockedDate = LockedDate;
        model.UnlockedDate = UnlockedDate;
        model.SkipReason = SkipReason;

        return model;
    }
}
