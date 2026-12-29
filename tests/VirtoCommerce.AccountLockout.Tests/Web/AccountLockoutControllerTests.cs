using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Routing;
using VirtoCommerce.AccountLockout.Web.Controllers.Api;
using Xunit;
using Permissions = VirtoCommerce.AccountLockout.Core.ModuleConstants.Security.Permissions;

namespace VirtoCommerce.AccountLockout.Tests.Web;

[Trait("Category", "Unit")]
public class AccountLockoutControllerTests
{
    [Fact]
    public void Actions_Should_RequireReadPermission_When_TheyAreHttpEndpoints()
    {
        // Arrange
        var actions = typeof(AccountLockoutController)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(x => x.GetCustomAttributes<HttpMethodAttribute>().Any())
            .ToList();

        // Act
        var policies = actions.Select(x => x.GetCustomAttribute<AuthorizeAttribute>()?.Policy).ToList();

        // Assert
        Assert.NotEmpty(actions);
        Assert.All(policies, x => Assert.Equal(Permissions.Read, x));
    }
}
