using System;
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
}
