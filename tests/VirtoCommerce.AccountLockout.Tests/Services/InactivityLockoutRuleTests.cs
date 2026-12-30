using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.AccountLockout.Data.Services;
using VirtoCommerce.Platform.Core.Security;
using Xunit;
using static VirtoCommerce.AccountLockout.Tests.TestData;

namespace VirtoCommerce.AccountLockout.Tests.Services;

[Trait("Category", "Unit")]
public class InactivityLockoutRuleTests
{
    private readonly Mock<IInactivityPolicyResolver> _policyResolver = new();
    private readonly Mock<IUserInactivityStateService> _stateService = new();
    private readonly Mock<IInactivityLockoutService> _lockoutService = new();
    private readonly Mock<ILockoutJournalService> _journalService = new();
    private readonly Dictionary<string, UserInactivityState> _states = [];

    public InactivityLockoutRuleTests()
    {
        _policyResolver.Setup(x => x.ResolveAsync(It.IsAny<ApplicationUser>())).ReturnsAsync(Policy());
        _stateService.Setup(x => x.GetByUserIdsAsync(It.IsAny<IEnumerable<string>>())).ReturnsAsync(_states);
        _journalService.Setup(x => x.GetLastLockDatesAsync(It.IsAny<IEnumerable<string>>())).ReturnsAsync(new Dictionary<string, DateTime>());
    }

    [Fact]
    public async Task ProcessAsync_Should_RecordMissingLock_When_LockedUserHasNoLockInJournal()
    {
        // Arrange
        var user = User(400);
        user.LockoutEnd = DateTimeOffset.MaxValue;
        _states[user.Id] = new UserInactivityState { UserId = user.Id, LockedDate = Now.AddDays(-1) };

        // Act
        await CreateRule().ProcessAsync([user], Now, CancellationToken.None);

        // Assert
        _lockoutService.Verify(x => x.RecordMissingLockAsync(user, It.IsAny<InactivityPolicy>(), user.LastLoginDate.Value, Now.AddDays(-1)), Times.Once);
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(-10, false)]
    public async Task ProcessAsync_Should_RecordMissingLockOnlyForNewerMark_When_JournalHasLock(int journalDaysAgo, bool isRecorded)
    {
        // Arrange
        var user = User(400);
        user.LockoutEnd = DateTimeOffset.MaxValue;
        _states[user.Id] = new UserInactivityState { UserId = user.Id, LockedDate = Now.AddDays(-1) };
        _journalService
            .Setup(x => x.GetLastLockDatesAsync(It.IsAny<IEnumerable<string>>()))
            .ReturnsAsync(new Dictionary<string, DateTime> { [user.Id] = Now.AddDays(journalDaysAgo) });

        // Act
        await CreateRule().ProcessAsync([user], Now, CancellationToken.None);

        // Assert
        _lockoutService.Verify(x => x.RecordMissingLockAsync(It.IsAny<ApplicationUser>(), It.IsAny<InactivityPolicy>(), It.IsAny<DateTime>(), It.IsAny<DateTime>()), isRecorded ? Times.Never : Times.Once);
    }

    [Fact]
    public async Task ProcessAsync_Should_LockUser_When_UserIsPastLimit()
    {
        // Arrange
        var user = User(400);

        // Act
        await CreateRule().ProcessAsync([user], Now, CancellationToken.None);

        // Assert
        _lockoutService.Verify(x => x.LockAsync(user, It.IsAny<InactivityPolicy>(), It.Is<InactivityDecision>(d => d.Action == InactivityAction.Lock), Now), Times.Once);
    }

    [Fact]
    public async Task ProcessAsync_Should_ClearOldWarningBeforeNewOne_When_UserSignedInAfterIt()
    {
        // Arrange
        var user = User(84);
        _states[user.Id] = new UserInactivityState { UserId = user.Id, WarningDay = 1, WarningDate = Now.AddDays(-200) };

        // Act
        await CreateRule().ProcessAsync([user], Now, CancellationToken.None);

        // Assert
        _stateService.Verify(x => x.ClearWarningAsync(user.Id), Times.Once);
        _lockoutService.Verify(x => x.WarnAsync(user, It.IsAny<InactivityPolicy>(), It.Is<InactivityDecision>(d => d.WarningDay == 7 && d.PreviousWarningDay == null), Now), Times.Once);
    }

    [Fact]
    public async Task ProcessAsync_Should_ContinueWithNextUser_When_ProcessingOfUserFails()
    {
        // Arrange
        var failingUser = User(400);
        var nextUser = User(400);
        _lockoutService.Setup(x => x.LockAsync(failingUser, It.IsAny<InactivityPolicy>(), It.IsAny<InactivityDecision>(), Now)).ThrowsAsync(new InvalidOperationException());

        // Act
        await CreateRule().ProcessAsync([failingUser, nextUser], Now, CancellationToken.None);

        // Assert
        _lockoutService.Verify(x => x.LockAsync(nextUser, It.IsAny<InactivityPolicy>(), It.IsAny<InactivityDecision>(), Now), Times.Once);
    }

    [Fact]
    public async Task ProcessAsync_Should_ReconcileLock_When_UserMarkedLockedIsNotLocked()
    {
        // Arrange
        var user = User(400);
        _states[user.Id] = new UserInactivityState { UserId = user.Id, LockedDate = Now.AddDays(-3) };

        // Act
        await CreateRule().ProcessAsync([user], Now, CancellationToken.None);

        // Assert
        _lockoutService.Verify(x => x.ReconcileLockAsync(user, It.IsAny<DateTime>(), Now), Times.Once);
        _lockoutService.Verify(x => x.LockAsync(It.IsAny<ApplicationUser>(), It.IsAny<InactivityPolicy>(), It.IsAny<InactivityDecision>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task ProcessAsync_Should_LogInvalidPolicyOncePerPolicy_When_PolicyIsInvalid()
    {
        // Arrange
        var logger = new Mock<ILogger<InactivityLockoutRule>>();
        SetupInvalidPolicyOfUser();
        var storeUser = User(400);
        storeUser.StoreId = "store";

        // Act
        await CreateRule(logger.Object).ProcessAsync([User(400), User(400), storeUser], Now, CancellationToken.None);

        // Assert
        logger.Verify(x => x.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), null, It.IsAny<Func<It.IsAnyType, Exception, string>>()), Times.Exactly(2));
        _lockoutService.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ProcessAsync_Should_LogInvalidPolicyOfAppliedUserType_When_AdministratorHasOtherUserType()
    {
        // Arrange
        var logger = new Mock<ILogger<InactivityLockoutRule>>();
        SetupInvalidPolicyOfUser();
        var administrator = User(400);
        administrator.IsAdministrator = true;

        // Act
        await CreateRule(logger.Object).ProcessAsync([administrator, User(400)], Now, CancellationToken.None);

        // Assert
        logger.Verify(x => x.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), null, It.IsAny<Func<It.IsAnyType, Exception, string>>()), Times.Exactly(2));
    }

    private void SetupInvalidPolicyOfUser()
    {
        _policyResolver
            .Setup(x => x.ResolveAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync((ApplicationUser user) => new InactivityPolicy
            {
                UserType = user.IsAdministrator ? "Administrator" : user.UserType,
                StoreId = user.StoreId,
                ValidationError = "Days until lock must be from 1",
            });
    }

    private InactivityLockoutRule CreateRule(ILogger<InactivityLockoutRule> logger = null)
    {
        return new InactivityLockoutRule(_policyResolver.Object, _stateService.Object, _lockoutService.Object, _journalService.Object, logger ?? NullLogger<InactivityLockoutRule>.Instance);
    }
}
