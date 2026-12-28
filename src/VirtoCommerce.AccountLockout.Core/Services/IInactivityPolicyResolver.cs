using System.Threading.Tasks;
using VirtoCommerce.AccountLockout.Core.Models;

namespace VirtoCommerce.AccountLockout.Core.Services;

public interface IInactivityPolicyResolver
{
    Task<InactivityPolicy> ResolveAsync(string userType, string storeId);
}
