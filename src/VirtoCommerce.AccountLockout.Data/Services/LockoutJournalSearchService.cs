using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.AccountLockout.Data.Models;
using VirtoCommerce.AccountLockout.Data.Repositories;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.AccountLockout.Data.Services;

public class LockoutJournalSearchService(Func<IAccountLockoutRepository> repositoryFactory) : ILockoutJournalSearchService
{
    public virtual async Task<LockoutJournalSearchResult> SearchAsync(LockoutJournalSearchCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        using var repository = repositoryFactory();
        var query = BuildQuery(repository, criteria);

        var result = AbstractTypeFactory<LockoutJournalSearchResult>.TryCreateInstance();
        result.TotalCount = await query.CountAsync();

        if (criteria.Take > 0)
        {
            var sortInfos = criteria.SortInfos.IsNullOrEmpty()
                ? [new SortInfo { SortColumn = nameof(LockoutJournalEntryEntity.EventDate), SortDirection = SortDirection.Descending }]
                : criteria.SortInfos.ToList();

            if (!sortInfos.Any(x => x.SortColumn.EqualsIgnoreCase(nameof(LockoutJournalEntryEntity.Id))))
            {
                sortInfos.Add(new SortInfo { SortColumn = nameof(LockoutJournalEntryEntity.Id) });
            }

            var entities = await query.OrderBySortInfos(sortInfos).Skip(criteria.Skip).Take(criteria.Take).ToListAsync();
            result.Results = entities.Select(x => x.ToModel(AbstractTypeFactory<LockoutJournalEntry>.TryCreateInstance())).ToList();
        }

        return result;
    }

    protected virtual IQueryable<LockoutJournalEntryEntity> BuildQuery(IAccountLockoutRepository repository, LockoutJournalSearchCriteria criteria)
    {
        var query = repository.JournalEntries.AsNoTracking();

        if (!criteria.ObjectIds.IsNullOrEmpty())
        {
            query = query.Where(x => criteria.ObjectIds.Contains(x.Id));
        }

        if (!string.IsNullOrEmpty(criteria.UserId))
        {
            query = query.Where(x => x.UserId == criteria.UserId);
        }

        if (!string.IsNullOrEmpty(criteria.StoreId))
        {
            query = query.Where(x => x.StoreId == criteria.StoreId);
        }

        if (!string.IsNullOrEmpty(criteria.UserType))
        {
            query = query.Where(x => x.UserType == criteria.UserType);
        }

        if (!criteria.EventTypes.IsNullOrEmpty())
        {
            var eventTypes = criteria.EventTypes.Select(x => x.ToString()).ToList();
            query = query.Where(x => eventTypes.Contains(x.EventType));
        }

        if (criteria.StartDate != null)
        {
            query = query.Where(x => x.EventDate >= criteria.StartDate);
        }

        if (criteria.EndDate != null)
        {
            query = query.Where(x => x.EventDate <= criteria.EndDate);
        }

        return query;
    }
}
