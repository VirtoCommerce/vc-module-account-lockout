using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.AccountLockout.Data.Models;
using VirtoCommerce.AccountLockout.Data.Repositories;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.AccountLockout.Data.Services;

public class LockoutJournalService(Func<IAccountLockoutRepository> repositoryFactory) : ILockoutJournalService
{
    public virtual async Task AddAsync(LockoutJournalEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        using var repository = repositoryFactory();
        var entity = AbstractTypeFactory<LockoutJournalEntryEntity>.TryCreateInstance().FromModel(entry);
        repository.Add(entity);
        await repository.UnitOfWork.CommitAsync();

        entry.Id = entity.Id;
    }

    public virtual async Task<bool> IsLockRecordedAsync(string userId, DateTime lockedDate)
    {
        using var repository = repositoryFactory();

        return await repository.JournalEntries
            .AnyAsync(x => x.UserId == userId && x.EventType == nameof(LockoutJournalEventType.Locked) && x.EventDate >= lockedDate);
    }

    public virtual async Task<IDictionary<string, DateTime>> GetLastLockDatesAsync(IEnumerable<string> userIds)
    {
        ArgumentNullException.ThrowIfNull(userIds);

        var ids = userIds.Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
        using var repository = repositoryFactory();

        return await repository.JournalEntries
            .Where(x => ids.Contains(x.UserId) && x.EventType == nameof(LockoutJournalEventType.Locked))
            .GroupBy(x => x.UserId)
            .Select(x => new { UserId = x.Key, EventDate = x.Max(y => y.EventDate) })
            .ToDictionaryAsync(x => x.UserId, x => x.EventDate);
    }
}
