using System.Threading.Tasks;
using VirtoCommerce.AccountLockout.Core.Models;

namespace VirtoCommerce.AccountLockout.Core.Services;

public interface ILockoutJournalSearchService
{
    Task<LockoutJournalSearchResult> SearchAsync(LockoutJournalSearchCriteria criteria);
}
