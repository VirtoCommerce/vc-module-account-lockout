using System.Threading.Tasks;
using VirtoCommerce.AccountLockout.Data.Services;
using Xunit;
using static VirtoCommerce.AccountLockout.Tests.TestData;

namespace VirtoCommerce.AccountLockout.Tests.Data;

[Trait("Category", "Unit")]
public class UserInactivityStateServiceTests : DatabaseTestsBase
{
    private const string UserId = "user-1";

    [Fact]
    public async Task TryMarkWarningAsync_Should_CreateStateWithWarningDay_When_UserHasNoState()
    {
        // Act
        var marked = await CreateService().TryMarkWarningAsync(UserId, null, 7, Now);

        // Assert
        Assert.True(marked);
        var state = (await CreateService().GetByUserIdsAsync([UserId]))[UserId];
        Assert.Equal(7, state.WarningDay);
        Assert.Equal(Now, state.WarningDate);
    }

    [Fact]
    public async Task TryMarkWarningAsync_Should_ReturnFalse_When_AnotherRunMarkedSameWarningDay()
    {
        // Arrange
        await CreateService().TryMarkWarningAsync(UserId, null, 7, Now);

        // Act
        var marked = await CreateService().TryMarkWarningAsync(UserId, null, 7, Now);

        // Assert
        Assert.False(marked);
    }

    [Fact]
    public async Task TryMarkWarningAsync_Should_MarkNextWarningDay_When_PreviousDayMatches()
    {
        // Arrange
        await CreateService().TryMarkWarningAsync(UserId, null, 7, Now.AddDays(-6));

        // Act
        var marked = await CreateService().TryMarkWarningAsync(UserId, 7, 1, Now);

        // Assert
        Assert.True(marked);
        Assert.Equal(1, (await CreateService().GetByUserIdsAsync([UserId]))[UserId].WarningDay);
    }

    [Fact]
    public async Task TryMarkWarningAsync_Should_ReturnFalse_When_UserIsLockedByModule()
    {
        // Arrange
        await CreateService().TryMarkLockedAsync(UserId, Now);

        // Act
        var marked = await CreateService().TryMarkWarningAsync(UserId, null, 7, Now);

        // Assert
        Assert.False(marked);
    }

    [Fact]
    public async Task RevertWarningAsync_Should_RestorePreviousWarningDayAndDate_When_NextWarningDayIsMarked()
    {
        // Arrange
        var previousWarningDate = Now.AddDays(-6);
        await CreateService().TryMarkWarningAsync(UserId, null, 7, previousWarningDate);
        await CreateService().TryMarkWarningAsync(UserId, 7, 1, Now);

        // Act
        await CreateService().RevertWarningAsync(UserId, 1, 7, previousWarningDate);

        // Assert
        var state = (await CreateService().GetByUserIdsAsync([UserId]))[UserId];
        Assert.Equal(7, state.WarningDay);
        Assert.Equal(previousWarningDate, state.WarningDate);
    }

    [Fact]
    public async Task TryMarkLockedAsync_Should_ReturnFalse_When_UserIsAlreadyMarkedLocked()
    {
        // Arrange
        await CreateService().TryMarkLockedAsync(UserId, Now);

        // Act
        var marked = await CreateService().TryMarkLockedAsync(UserId, Now);

        // Assert
        Assert.False(marked);
    }

    [Fact]
    public async Task RevertLockAsync_Should_AllowLockAgain_When_UserIsMarkedLocked()
    {
        // Arrange
        await CreateService().TryMarkLockedAsync(UserId, Now);

        // Act
        await CreateService().RevertLockAsync(UserId);

        // Assert
        Assert.Null((await CreateService().GetByUserIdsAsync([UserId]))[UserId].LockedDate);
        Assert.True(await CreateService().TryMarkLockedAsync(UserId, Now));
    }

    [Fact]
    public async Task TryMarkUnlockedAsync_Should_ClearLockAndWarningAndSetUnlockedDate_When_ModuleLockedUser()
    {
        // Arrange
        await CreateService().TryMarkWarningAsync(UserId, null, 1, Now.AddDays(-2));
        await CreateService().TryMarkLockedAsync(UserId, Now.AddDays(-1));

        // Act
        var marked = await CreateService().TryMarkUnlockedAsync(UserId, Now);

        // Assert
        Assert.True(marked);
        var state = (await CreateService().GetByUserIdsAsync([UserId]))[UserId];
        Assert.Null(state.LockedDate);
        Assert.Null(state.WarningDay);
        Assert.Equal(Now, state.UnlockedDate);
    }

    [Fact]
    public async Task TryMarkUnlockedAsync_Should_ReturnFalse_When_ModuleDidNotLockUser()
    {
        // Act
        var marked = await CreateService().TryMarkUnlockedAsync(UserId, Now);

        // Assert
        Assert.False(marked);
    }

    [Fact]
    public async Task MarkUnlockedAsync_Should_SetUnlockedDate_When_ModuleDidNotLockUser()
    {
        // Act
        await CreateService().MarkUnlockedAsync(UserId, Now);

        // Assert
        var state = (await CreateService().GetByUserIdsAsync([UserId]))[UserId];
        Assert.Null(state.LockedDate);
        Assert.Equal(Now, state.UnlockedDate);
    }

    [Fact]
    public async Task GetUserIdsUnlockedSinceAsync_Should_ReturnOnlyUsersUnlockedSinceDate_When_OthersWereUnlockedEarlierOrNever()
    {
        // Arrange
        await CreateService().MarkUnlockedAsync("recent", Now.AddDays(-5));
        await CreateService().MarkUnlockedAsync("earlier", Now.AddDays(-20));
        await CreateService().TryMarkWarningAsync("never", null, 7, Now);

        // Act
        var userIds = await CreateService().GetUserIdsUnlockedSinceAsync(Now.AddDays(-10));

        // Assert
        Assert.Equal("recent", Assert.Single(userIds));
    }

    [Fact]
    public async Task MarkUnlockedAsync_Should_ClearLockAndWarning_When_ModuleLockedUser()
    {
        // Arrange
        await CreateService().TryMarkWarningAsync(UserId, null, 1, Now.AddDays(-2));
        await CreateService().TryMarkLockedAsync(UserId, Now.AddDays(-1));

        // Act
        await CreateService().MarkUnlockedAsync(UserId, Now);

        // Assert
        var state = (await CreateService().GetByUserIdsAsync([UserId]))[UserId];
        Assert.Null(state.LockedDate);
        Assert.Null(state.WarningDay);
        Assert.Equal(Now, state.UnlockedDate);
    }

    [Fact]
    public async Task TrySetSkipReasonAsync_Should_ReturnFalse_When_SameReasonIsAlreadySet()
    {
        // Arrange
        await CreateService().TrySetSkipReasonAsync(UserId, "LockoutDisabled");

        // Act
        var set = await CreateService().TrySetSkipReasonAsync(UserId, "LockoutDisabled");

        // Assert
        Assert.False(set);
    }

    [Fact]
    public async Task DeleteAsync_Should_RemoveState_When_UserHasState()
    {
        // Arrange
        await CreateService().TryMarkLockedAsync(UserId, Now);

        // Act
        await CreateService().DeleteAsync(UserId);

        // Assert
        Assert.Empty(await CreateService().GetByUserIdsAsync([UserId]));
    }

    private UserInactivityStateService CreateService()
    {
        return new UserInactivityStateService(CreateRepository);
    }
}
