using Moq;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.AccountLockout.Tests;

internal static class ScopedFactory
{
    public static IScopedFactory<T> Of<T>(T value)
        where T : class
    {
        var service = Mock.Of<IScopedService<T>>(x => x.Value == value);

        return Mock.Of<IScopedFactory<T>>(x => x.Create() == service);
    }
}
