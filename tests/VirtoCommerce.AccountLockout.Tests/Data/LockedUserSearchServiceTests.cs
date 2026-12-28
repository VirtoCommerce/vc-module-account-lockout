using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Moq;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Data.Services;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Security.Search;
using Xunit;
using static VirtoCommerce.AccountLockout.Tests.TestData;

namespace VirtoCommerce.AccountLockout.Tests.Data;

[Trait("Category", "Unit")]
public class LockedUserSearchServiceTests : DatabaseTestsBase
{
    private readonly List<ApplicationUser> _users = [];
    private readonly Mock<IUserSearchService> _userSearchService = new();

    public LockedUserSearchServiceTests()
    {
        _userSearchService
            .Setup(x => x.SearchUsersAsync(It.IsAny<UserSearchCriteria>()))
            .ReturnsAsync((UserSearchCriteria criteria) => new UserSearchResult
            {
                Results = _users
                    .Where(x => criteria.ObjectIds.Contains(x.Id) && (criteria.StoreId == null || x.StoreId == criteria.StoreId))
                    .Take(criteria.Take)
                    .ToList(),
            });
    }

    [Fact]
    public async Task SearchAsync_Should_ReturnLockedUsersNewestFirst_When_OtherUserIsOnlyWarned()
    {
        // Arrange
        var stateService = new UserInactivityStateService(CreateRepository);
        var older = AddUser();
        var newer = AddUser();
        var warned = AddUser();
        await stateService.TryMarkLockedAsync(older.Id, Now.AddDays(-2));
        await stateService.TryMarkLockedAsync(newer.Id, Now.AddDays(-1));
        await stateService.TryMarkWarningAsync(warned.Id, null, 7, Now);

        // Act
        var result = await CreateService().SearchAsync(new InactiveUserSearchCriteria { Take = 20 });

        // Assert
        Assert.Equal([newer.Id, older.Id], result.Results.Select(x => x.UserId));
        Assert.Equal(Now.AddDays(-1), result.Results.First().LockedDate);
    }

    [Fact]
    public async Task SearchAsync_Should_ReturnPageOfStoreUsers_When_StoreAndPagingAreSet()
    {
        // Arrange
        var stateService = new UserInactivityStateService(CreateRepository);
        var first = AddUser("store");
        var second = AddUser("store");
        var other = AddUser("other");
        await stateService.TryMarkLockedAsync(first.Id, Now.AddDays(-3));
        await stateService.TryMarkLockedAsync(second.Id, Now.AddDays(-2));
        await stateService.TryMarkLockedAsync(other.Id, Now.AddDays(-1));

        // Act
        var result = await CreateService().SearchAsync(new InactiveUserSearchCriteria { StoreId = "store", Skip = 1, Take = 1 });

        // Assert
        Assert.Equal(2, result.TotalCount);
        Assert.Equal(first.Id, Assert.Single(result.Results).UserId);
    }

    private ApplicationUser AddUser(string storeId = null)
    {
        var user = User(400);
        user.StoreId = storeId;
        _users.Add(user);

        return user;
    }

    private LockedUserSearchService CreateService()
    {
        return new LockedUserSearchService(CreateRepository, _userSearchService.Object);
    }
}
