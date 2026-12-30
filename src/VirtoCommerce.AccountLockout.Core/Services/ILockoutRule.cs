using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using VirtoCommerce.Platform.Core.Security;

namespace VirtoCommerce.AccountLockout.Core.Services;

public interface ILockoutRule
{
    Task ProcessAsync(IReadOnlyCollection<ApplicationUser> users, DateTime now, CancellationToken cancellationToken);
}
