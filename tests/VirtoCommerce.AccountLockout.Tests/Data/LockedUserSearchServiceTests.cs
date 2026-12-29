using System;
using System.Linq;
using System.Threading.Tasks;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Data.Services;
using VirtoCommerce.Platform.Core.Security;
using Xunit;
using static VirtoCommerce.AccountLockout.Tests.TestData;

namespace VirtoCommerce.AccountLockout.Tests.Data;

[Trait("Category", "Unit")]
public class LockedUserSearchServiceTests : SecurityDatabaseTestsBase
{
    [Fact]
    public async Task SearchAsync_Should_ReturnLockedUsersNewestFirst_When_OtherUserIsOnlyWarned()
    {
        // Arrange
        var stateService = new UserInactivityStateService(CreateRepository);
        var older = await AddUserAsync();
        var newer = await AddUserAsync();
        var warned = await AddUserAsync();
        await stateService.TryMarkLockedAsync(older.Id, Now.AddDays(-2));
        await stateService.TryMarkLockedAsync(newer.Id, Now.AddDays(-1));
        await stateService.TryMarkWarningAsync(warned.Id, null, 7, Now);
        await LockAsync(older, newer);

        // Act
        var result = await CreateService().SearchAsync(new InactiveUserSearchCriteria { Take = 20 });

        // Assert
        Assert.Equal(2, result.TotalCount);
        Assert.Equal([newer.Id, older.Id], result.Results.Select(x => x.UserId));
        Assert.Equal(Now.AddDays(-1), result.Results.First().LockedDate);
    }

    [Fact]
    public async Task SearchAsync_Should_ReturnRequestedPage_When_NoFilterIsSet()
    {
        // Arrange
        var stateService = new UserInactivityStateService(CreateRepository);
        var first = await AddUserAsync();
        var second = await AddUserAsync();
        var third = await AddUserAsync();
        await stateService.TryMarkLockedAsync(first.Id, Now.AddDays(-1));
        await stateService.TryMarkLockedAsync(second.Id, Now.AddDays(-2));
        await stateService.TryMarkLockedAsync(third.Id, Now.AddDays(-3));
        await LockAsync(first, second, third);

        // Act
        var result = await CreateService().SearchAsync(new InactiveUserSearchCriteria { Skip = 1, Take = 1 });

        // Assert
        Assert.Equal(3, result.TotalCount);
        Assert.Equal(second.Id, Assert.Single(result.Results).UserId);
    }

    [Fact]
    public async Task SearchAsync_Should_ReturnPageOfStoreUsers_When_StoreAndPagingAreSet()
    {
        // Arrange
        var stateService = new UserInactivityStateService(CreateRepository);
        var first = await AddUserAsync("store");
        var second = await AddUserAsync("store");
        var other = await AddUserAsync("other");
        await stateService.TryMarkLockedAsync(first.Id, Now.AddDays(-3));
        await stateService.TryMarkLockedAsync(second.Id, Now.AddDays(-2));
        await stateService.TryMarkLockedAsync(other.Id, Now.AddDays(-1));
        await LockAsync(first, second, other);

        // Act
        var result = await CreateService().SearchAsync(new InactiveUserSearchCriteria { StoreId = "store", Skip = 1, Take = 1 });

        // Assert
        Assert.Equal(2, result.TotalCount);
        Assert.Equal(first.Id, Assert.Single(result.Results).UserId);
    }

    private Task<ApplicationUser> AddUserAsync(string storeId = null)
    {
        var user = User(400);
        user.UserName = user.Id;
        user.StoreId = storeId;

        return SaveUserAsync(user);
    }

    [Fact]
    public async Task SearchAsync_Should_SkipUserNotLockedInPlatform_When_NoFilterIsSet()
    {
        // Arrange
        var stateService = new UserInactivityStateService(CreateRepository);
        var locked = await AddUserAsync();
        var notLocked = await AddUserAsync();
        await stateService.TryMarkLockedAsync(locked.Id, Now.AddDays(-2));
        await stateService.TryMarkLockedAsync(notLocked.Id, Now.AddDays(-1));
        await LockAsync(locked);

        // Act
        var result = await CreateService().SearchAsync(new InactiveUserSearchCriteria { Take = 20 });

        // Assert
        Assert.Equal(locked.Id, Assert.Single(result.Results).UserId);
    }

    [Fact]
    public async Task SearchAsync_Should_SkipUserNotLockedInPlatform_When_FilterIsSet()
    {
        // Arrange
        var stateService = new UserInactivityStateService(CreateRepository);
        var locked = await AddUserAsync("store");
        var notLocked = await AddUserAsync("store");
        await stateService.TryMarkLockedAsync(locked.Id, Now.AddDays(-2));
        await stateService.TryMarkLockedAsync(notLocked.Id, Now.AddDays(-1));
        await LockAsync(locked);

        // Act
        var result = await CreateService().SearchAsync(new InactiveUserSearchCriteria { StoreId = "store", Take = 20 });

        // Assert
        Assert.Equal(locked.Id, Assert.Single(result.Results).UserId);
    }

    private async Task LockAsync(params ApplicationUser[] users)
    {
        foreach (var user in users)
        {
            await SetLockoutEndAsync(user.Id, DateTimeOffset.MaxValue);
        }
    }

    private LockedUserSearchService CreateService()
    {
        return new LockedUserSearchService(CreateRepository, ScopedFactory.Of(CreateUserManager().Object), new TestTimeProvider(Now));
    }
}
