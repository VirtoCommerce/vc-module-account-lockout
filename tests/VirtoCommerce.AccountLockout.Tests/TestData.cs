using System;
using System.Collections.Generic;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.Platform.Core.Security;

namespace VirtoCommerce.AccountLockout.Tests;

internal static class TestData
{
    public static readonly DateTime Now = new(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);

    public static ApplicationUser User(int daysSinceSignIn, string email = "user@example.com", bool lockoutEnabled = true)
    {
        return new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = "user",
            Email = email,
            UserType = "Customer",
            CreatedDate = Now.AddDays(-1000),
            LastLoginDate = Now.AddDays(-daysSinceSignIn),
            LockoutEnabled = lockoutEnabled,
        };
    }

    public static InactivityPolicy Policy(InactivityLockoutMode mode = InactivityLockoutMode.Lock, int days = 90, IList<int> warningDays = null)
    {
        var policy = new InactivityPolicy
        {
            UserType = "Customer",
            Mode = mode,
            DaysUntilLock = days,
            WarningDays = warningDays ?? [7, 1],
        };
        policy.Validate();

        return policy;
    }

    public static InactivityDecision Decision(ApplicationUser user, int warningDay = 0, int? previousWarningDay = null, DateTime? previousWarningDate = null)
    {
        return new InactivityDecision
        {
            InactiveSince = user.LastLoginDate ?? user.CreatedDate,
            LockDate = (user.LastLoginDate ?? user.CreatedDate).AddDays(90),
            WarningDay = warningDay,
            DaysLeft = warningDay,
            PreviousWarningDay = previousWarningDay,
            PreviousWarningDate = previousWarningDate,
        };
    }
}
