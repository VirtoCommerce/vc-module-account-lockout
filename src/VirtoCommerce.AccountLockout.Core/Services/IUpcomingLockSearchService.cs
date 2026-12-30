using System.Threading.Tasks;
using VirtoCommerce.AccountLockout.Core.Models;

namespace VirtoCommerce.AccountLockout.Core.Services;

public interface IUpcomingLockSearchService
{
    Task<InactiveUserSearchResult> SearchAsync(InactiveUserSearchCriteria criteria);
}
