using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.DistributedLock;
using VirtoCommerce.Platform.Core.Jobs;
using VirtoCommerce.Platform.Core.Security;

namespace VirtoCommerce.AccountLockout.Data.Jobs;

public class AccountLockoutJob(
    IScopedFactory<UserManager<ApplicationUser>> userManagerFactory,
    IEnumerable<ILockoutRule> rules,
    IDistributedLock distributedLock,
    TimeProvider timeProvider,
    ILogger<AccountLockoutJob> logger)
    : IBackgroundJobHandler<AccountLockoutJobPayload>
{
    public const int PageSize = 100;
    public const string LockResource = "account-lockout:job";

    public virtual async Task Execute(AccountLockoutJobPayload payload, IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        var ran = await distributedLock.TryExecuteAsync(LockResource, ProcessUsersAsync, cancellationToken: cancellationToken);

        if (!ran)
        {
            logger.LogInformation("Account lockout: skipped, a previous run still holds the lock");
        }
    }

    protected virtual async Task ProcessUsersAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var lockoutRules = rules.ToList();
        var processed = 0;
        string lastUserId = null;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var users = await GetUsersAfterAsync(lastUserId, cancellationToken);

            if (users.Count == 0)
            {
                break;
            }

            foreach (var rule in lockoutRules)
            {
                await rule.ProcessAsync(users, now, cancellationToken);
            }

            processed += users.Count;
            lastUserId = users[^1].Id;

            if (users.Count < PageSize)
            {
                break;
            }
        }

        logger.LogInformation("Account lockout: the job checked {Count} user(s)", processed);
    }

    protected virtual async Task<IReadOnlyList<ApplicationUser>> GetUsersAfterAsync(string lastUserId, CancellationToken cancellationToken)
    {
        using var userManager = userManagerFactory.Create();
        var query = userManager.Value.Users.AsNoTracking();

        if (lastUserId != null)
        {
            query = query.Where(x => string.Compare(x.Id, lastUserId) > 0);
        }

        return await query
            .OrderBy(x => x.Id)
            .Take(PageSize)
            .ToListAsync(cancellationToken);
    }
}
