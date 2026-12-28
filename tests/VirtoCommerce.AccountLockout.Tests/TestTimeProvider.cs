using System;

namespace VirtoCommerce.AccountLockout.Tests;

public sealed class TestTimeProvider(DateTime utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(utcNow);
}
