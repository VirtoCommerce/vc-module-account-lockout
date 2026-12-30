using System;
using System.ComponentModel.DataAnnotations;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.AccountLockout.Data.Models;

public class LockoutJournalEntryEntity : Entity
{
    public const int DetailsMaxLength = 1024;

    [Required]
    [StringLength(128)]
    public string UserId { get; set; }

    [StringLength(128)]
    public string StoreId { get; set; }

    [StringLength(64)]
    public string UserType { get; set; }

    [Required]
    [StringLength(32)]
    public string EventType { get; set; }

    [Required]
    [StringLength(64)]
    public string Reason { get; set; }

    public DateTime EventDate { get; set; }

    public DateTime? InactiveSince { get; set; }

    public int? PolicyDays { get; set; }

    [StringLength(256)]
    public string Initiator { get; set; }

    [StringLength(DetailsMaxLength)]
    public string Details { get; set; }

    public virtual LockoutJournalEntry ToModel(LockoutJournalEntry model)
    {
        ArgumentNullException.ThrowIfNull(model);

        model.Id = Id;
        model.UserId = UserId;
        model.StoreId = StoreId;
        model.UserType = UserType;
        model.EventType = Enum.Parse<LockoutJournalEventType>(EventType);
        model.Reason = Reason;
        model.EventDate = EventDate;
        model.InactiveSince = InactiveSince;
        model.PolicyDays = PolicyDays;
        model.Initiator = Initiator;
        model.Details = Details;

        return model;
    }

    public virtual LockoutJournalEntryEntity FromModel(LockoutJournalEntry model)
    {
        ArgumentNullException.ThrowIfNull(model);

        Id = model.Id;
        UserId = model.UserId;
        StoreId = model.StoreId;
        UserType = model.UserType;
        EventType = model.EventType.ToString();
        Reason = model.Reason;
        EventDate = model.EventDate;
        InactiveSince = model.InactiveSince;
        PolicyDays = model.PolicyDays;
        Initiator = model.Initiator;
        Details = Truncate(model.Details, DetailsMaxLength);

        return this;
    }

    private static string Truncate(string value, int maxLength)
    {
        return value?.Length > maxLength ? value[..maxLength] : value;
    }
}
