using System.Threading.Tasks;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.Platform.Core.Security;

namespace VirtoCommerce.AccountLockout.Core.Services;

public interface IInactivityPolicyResolver
{
    Task<InactivityPolicy> ResolveAsync(ApplicationUser user);

    Task<InactivityPolicy> ResolveAsync(string userType, string storeId);
}
