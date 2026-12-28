using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.Platform.Core.DistributedLock;
using VirtoCommerce.Platform.Core.Jobs;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Security.Search;

namespace VirtoCommerce.AccountLockout.Data.Jobs;

public class AccountLockoutJob(
    IUserSearchService userSearchService,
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

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var criteria = new UserSearchCriteria
            {
                Sort = nameof(ApplicationUser.Id),
                Skip = processed,
                Take = PageSize,
            };

            var users = (await userSearchService.SearchUsersAsync(criteria)).Results;

            if (users.Count == 0)
            {
                break;
            }

            foreach (var rule in lockoutRules)
            {
                await rule.ProcessAsync(users.ToList(), now, cancellationToken);
            }

            processed += users.Count;

            if (users.Count < PageSize)
            {
                break;
            }
        }

        logger.LogInformation("Account lockout: the job checked {Count} user(s)", processed);
    }
}
