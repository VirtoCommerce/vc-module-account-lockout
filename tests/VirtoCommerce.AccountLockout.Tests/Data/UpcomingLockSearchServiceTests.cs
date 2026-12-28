using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.AccountLockout.Data.Services;
using VirtoCommerce.Platform.Core.Security;
using Xunit;
using static VirtoCommerce.AccountLockout.Tests.TestData;

namespace VirtoCommerce.AccountLockout.Tests.Data;

[Trait("Category", "Unit")]
public sealed class UpcomingLockSearchServiceTests : DatabaseTestsBase
{
    private const string StoreId = "B2B-store";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly SqliteSecurityDbContext _securityDbContext;
    private readonly Mock<IInactivityPolicyResolver> _policyResolver = new();

    public UpcomingLockSearchServiceTests()
    {
        _connection.Open();
        _securityDbContext = new SqliteSecurityDbContext(new DbContextOptionsBuilder<SqliteSecurityDbContext>().UseSqlite(_connection).Options);
        _securityDbContext.Database.EnsureCreated();

        SetupPolicy(string.Empty, Policy());
    }

    public override void Dispose()
    {
        _securityDbContext.Dispose();
        _connection.Dispose();
        base.Dispose();
    }

    [Fact]
    public async Task SearchAsync_Should_ReturnUserWhoWasNotWarned_When_LockIsWithinDays()
    {
        // Arrange
        var withoutEmail = await AddUserAsync("no-email", 85, x => x.Email = null);
        await AddUserAsync("later", 70);

        // Act
        var result = await SearchAsync(withinDays: 14);

        // Assert
        var row = Assert.Single(result.Results);
        Assert.Equal(withoutEmail.Id, row.UserId);
        Assert.Null(row.WarningDay);
        Assert.Equal(Now.AddDays(5), row.ExpectedLockDate);
        Assert.Equal(InactivityLockoutMode.Lock, row.Mode);
    }

    [Fact]
    public async Task SearchAsync_Should_UseThirtyDays_When_DaysAreNotSet()
    {
        // Arrange
        await AddUserAsync("within", 65);
        await AddUserAsync("beyond", 55);

        // Act
        var result = await SearchAsync(withinDays: null);

        // Assert
        Assert.Equal("within", Assert.Single(result.Results).UserName);
    }

    [Fact]
    public async Task SearchAsync_Should_ReturnOnlyUnlockedUser_When_OthersAreLockedOrHaveLockoutDisabled()
    {
        // Arrange
        await AddUserAsync("locked", 85, x => x.LockoutEnd = DateTimeOffset.MaxValue);
        await AddUserAsync("excluded", 85, x => x.LockoutEnabled = false);
        await AddUserAsync("unlocked", 85, x => x.LockoutEnd = DateTimeOffset.MinValue);

        // Act
        var result = await SearchAsync(withinDays: 7);

        // Assert
        Assert.Equal("unlocked", Assert.Single(result.Results).UserName);
    }

    [Fact]
    public async Task SearchAsync_Should_CountPeriodFromUnlock_When_UserWasUnlocked()
    {
        // Arrange
        var user = await AddUserAsync("unlocked", 400);
        await new UserInactivityStateService(CreateRepository).MarkUnlockedAsync(user.Id, Now.AddDays(-10));

        // Act
        var result = await SearchAsync(withinDays: 30);

        // Assert
        Assert.Empty(result.Results);
    }

    [Fact]
    public async Task SearchAsync_Should_SkipUser_When_LockDateHasPassed()
    {
        // Arrange
        SetupPolicy(StoreId, Policy(InactivityLockoutMode.NotifyOnly));
        await AddUserAsync("passed", 95);
        await AddUserAsync("notified", 400, x => x.StoreId = StoreId);
        await AddUserAsync("within", 85);

        // Act
        var result = await SearchAsync(withinDays: 14);

        // Assert
        Assert.Equal("within", Assert.Single(result.Results).UserName);
    }

    [Fact]
    public async Task SearchAsync_Should_ReturnUser_When_UnlockStartedPeriodAgainLongAfterSignIn()
    {
        // Arrange
        var user = await AddUserAsync("unlocked", 400);
        await new UserInactivityStateService(CreateRepository).MarkUnlockedAsync(user.Id, Now.AddDays(-85));

        // Act
        var result = await SearchAsync(withinDays: 14);

        // Assert
        Assert.Equal(Now.AddDays(5), Assert.Single(result.Results).ExpectedLockDate);
    }

    [Fact]
    public async Task SearchAsync_Should_CountPeriodFromCreation_When_UserNeverSignedIn()
    {
        // Arrange
        await AddUserAsync("never", 0, x =>
        {
            x.LastLoginDate = null;
            x.CreatedDate = Now.AddDays(-88);
        });

        // Act
        var result = await SearchAsync(withinDays: 7);

        // Assert
        Assert.Equal(Now.AddDays(2), Assert.Single(result.Results).ExpectedLockDate);
    }

    [Fact]
    public async Task SearchAsync_Should_UsePolicyOfStore_When_UserHasStore()
    {
        // Arrange
        SetupPolicy(StoreId, Policy(InactivityLockoutMode.NotifyOnly, days: 30));
        SetupPolicy("off-store", Policy(InactivityLockoutMode.Off, days: 30));
        await AddUserAsync("global", 28);
        await AddUserAsync("store", 28, x => x.StoreId = StoreId);
        await AddUserAsync("off", 28, x => x.StoreId = "off-store");

        // Act
        var result = await SearchAsync(withinDays: 7);

        // Assert
        var row = Assert.Single(result.Results);
        Assert.Equal("store", row.UserName);
        Assert.Equal(InactivityLockoutMode.NotifyOnly, row.Mode);
    }

    [Fact]
    public async Task SearchAsync_Should_ReturnPageSortedByLockDate_When_PagingIsSet()
    {
        // Arrange
        await AddUserAsync("third", 84);
        await AddUserAsync("first", 88);
        await AddUserAsync("second", 86);

        // Act
        var result = await SearchAsync(withinDays: 7, skip: 1, take: 1);

        // Assert
        Assert.Equal(3, result.TotalCount);
        Assert.Equal("second", Assert.Single(result.Results).UserName);
    }

    private void SetupPolicy(string storeId, InactivityPolicy policy)
    {
        _policyResolver.Setup(x => x.ResolveAsync("Customer", storeId)).ReturnsAsync(policy);
    }

    private async Task<ApplicationUser> AddUserAsync(string userName, int daysSinceSignIn, Action<ApplicationUser> configure = null)
    {
        var user = User(daysSinceSignIn);
        user.UserName = userName;
        user.NormalizedUserName = userName.ToUpperInvariant();
        configure?.Invoke(user);

        var createdDate = user.CreatedDate;
        _securityDbContext.Users.Add(user);
        await _securityDbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        await RestoreCreatedDateAsync(user.Id, createdDate);

        return user;
    }

    private Task RestoreCreatedDateAsync(string userId, DateTime createdDate)
    {
        return _securityDbContext.Users
            .Where(x => x.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CreatedDate, createdDate), TestContext.Current.CancellationToken);
    }

    private Task<InactiveUserSearchResult> SearchAsync(int? withinDays, int skip = 0, int take = 20)
    {
        var userManager = new Mock<UserManager<ApplicationUser>>(Mock.Of<IUserStore<ApplicationUser>>(), null, null, null, null, null, null, null, null);
        userManager.Setup(x => x.Users).Returns(_securityDbContext.Users);

        var service = new UpcomingLockSearchService(
            ScopedFactory.Of(userManager.Object),
            new UserInactivityStateService(CreateRepository),
            _policyResolver.Object,
            new TestTimeProvider(Now));

        return service.SearchAsync(new InactiveUserSearchCriteria { LockWithinDays = withinDays, Skip = skip, Take = take });
    }
}
