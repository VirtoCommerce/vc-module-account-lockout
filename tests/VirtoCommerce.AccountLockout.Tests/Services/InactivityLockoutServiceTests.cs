using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VirtoCommerce.AccountLockout.Core;
using VirtoCommerce.AccountLockout.Core.Events;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.AccountLockout.Data.Services;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Security;
using Xunit;
using static VirtoCommerce.AccountLockout.Tests.TestData;

namespace VirtoCommerce.AccountLockout.Tests.Services;

[Trait("Category", "Unit")]
public class InactivityLockoutServiceTests
{
    private readonly Mock<IUserInactivityStateService> _stateService = new();
    private readonly Mock<ILockoutJournalService> _journalService = new();
    private readonly Mock<IEventPublisher> _eventPublisher = new();
    private readonly Mock<IUserLockoutService> _userLockoutService = new();
    private readonly Mock<IUserSessionsService> _userSessionsService = new();
    private readonly Mock<UserManager<ApplicationUser>> _userManager = new(Mock.Of<IUserStore<ApplicationUser>>(), null, null, null, null, null, null, null, null);

    [Fact]
    public async Task WarnAsync_Should_PublishEventAndWriteJournal_When_WarningDayIsMarked()
    {
        // Arrange
        var user = User(83);
        _stateService.Setup(x => x.TryMarkWarningAsync(user.Id, null, 7, Now)).ReturnsAsync(true);

        // Act
        var result = await CreateService().WarnAsync(user, Policy(), Decision(user, warningDay: 7), Now);

        // Assert
        Assert.True(result);
        _eventPublisher.Verify(x => x.Publish(It.Is<UserInactivityWarnedEvent>(e => e.User == user && e.WarningDay == 7 && e.DaysLeft == 7), default), Times.Once);
        _journalService.Verify(x => x.AddAsync(It.Is<LockoutJournalEntry>(e => e.EventType == LockoutJournalEventType.WarningSent && e.UserId == user.Id && e.PolicyDays == 90)), Times.Once);
    }

    [Fact]
    public async Task WarnAsync_Should_KeepWarning_When_JournalEntryFails()
    {
        // Arrange
        var user = User(83);
        _stateService.Setup(x => x.TryMarkWarningAsync(user.Id, null, 7, Now)).ReturnsAsync(true);
        _journalService.Setup(x => x.AddAsync(It.IsAny<LockoutJournalEntry>())).ThrowsAsync(new InvalidOperationException());

        // Act
        var result = await CreateService().WarnAsync(user, Policy(), Decision(user, warningDay: 7), Now);

        // Assert
        Assert.True(result);
        _stateService.Verify(x => x.RevertWarningAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int?>(), It.IsAny<DateTime?>()), Times.Never);
    }

    [Fact]
    public async Task WarnAsync_Should_DoNothing_When_AnotherRunMarkedWarningDay()
    {
        // Arrange
        var user = User(83);
        _stateService.Setup(x => x.TryMarkWarningAsync(user.Id, null, 7, Now)).ReturnsAsync(false);

        // Act
        var result = await CreateService().WarnAsync(user, Policy(), Decision(user, warningDay: 7), Now);

        // Assert
        Assert.False(result);
        _eventPublisher.VerifyNoOtherCalls();
        _journalService.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task WarnAsync_Should_RevertWarningDayAndWriteNoJournal_When_WarnedEventFails()
    {
        // Arrange
        var user = User(89);
        var previousWarningDate = Now.AddDays(-6);
        _stateService.Setup(x => x.TryMarkWarningAsync(user.Id, 7, 1, Now)).ReturnsAsync(true);
        _eventPublisher.Setup(x => x.Publish(It.IsAny<UserInactivityWarnedEvent>(), default)).ThrowsAsync(new InvalidOperationException());

        // Act
        var action = () => CreateService().WarnAsync(user, Policy(), Decision(user, warningDay: 1, previousWarningDay: 7, previousWarningDate: previousWarningDate), Now);

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(action);
        _stateService.Verify(x => x.RevertWarningAsync(user.Id, 1, 7, previousWarningDate), Times.Once);
        _journalService.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task LockAsync_Should_LockThroughLockoutServiceAndWriteJournal_When_UserIsStillInactive()
    {
        // Arrange
        var user = User(400);
        SetupCurrentUser(user);
        _stateService.Setup(x => x.TryMarkLockedAsync(user.Id, Now)).ReturnsAsync(true);
        _userLockoutService.Setup(x => x.LockAsync(It.IsAny<ApplicationUser>())).ReturnsAsync(IdentityResult.Success);

        // Act
        var result = await CreateService().LockAsync(user, Policy(), Decision(user), Now);

        // Assert
        Assert.True(result);
        _journalService.Verify(x => x.AddAsync(It.Is<LockoutJournalEntry>(e => e.EventType == LockoutJournalEventType.Locked && e.Initiator == InactivityLockoutService.SystemInitiator)), Times.Once);
        _eventPublisher.Verify(x => x.Publish(It.IsAny<UserLockedForInactivityEvent>(), default), Times.Once);
        _stateService.Verify(x => x.RevertLockAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task LockAsync_Should_RevertMarkAndNotLock_When_UserSignedInAfterPageWasRead()
    {
        // Arrange
        var user = User(400);
        SetupCurrentUser(user).LastLoginDate = Now.AddMinutes(-5);
        _stateService.Setup(x => x.TryMarkLockedAsync(user.Id, Now)).ReturnsAsync(true);

        // Act
        var result = await CreateService().LockAsync(user, Policy(), Decision(user), Now);

        // Assert
        Assert.False(result);
        _userLockoutService.Verify(x => x.LockAsync(It.IsAny<ApplicationUser>()), Times.Never);
        _stateService.Verify(x => x.RevertLockAsync(user.Id), Times.Once);
        _journalService.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task LockAsync_Should_RevertMarkAndJournalSkipWithErrors_When_PlatformRefusesLock()
    {
        // Arrange
        var user = User(400);
        SetupCurrentUser(user);
        _stateService.Setup(x => x.TryMarkLockedAsync(user.Id, Now)).ReturnsAsync(true);
        _stateService.Setup(x => x.TrySetSkipReasonAsync(user.Id, ModuleConstants.SkipReasons.LockRejected)).ReturnsAsync(true);
        _userLockoutService.Setup(x => x.LockAsync(It.IsAny<ApplicationUser>())).ReturnsAsync(IdentityResult.Failed(new IdentityError { Code = "InvalidEmail" }));

        // Act
        var result = await CreateService().LockAsync(user, Policy(), Decision(user), Now);

        // Assert
        Assert.False(result);
        _stateService.Verify(x => x.RevertLockAsync(user.Id), Times.Once);
        _journalService.Verify(x => x.AddAsync(It.Is<LockoutJournalEntry>(e =>
            e.EventType == LockoutJournalEventType.Skipped && e.UserId == user.Id && e.Details.Contains("InvalidEmail"))), Times.Once);
        _journalService.VerifyNoOtherCalls();
        _eventPublisher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task LockAsync_Should_WriteNoJournal_When_PlatformRefusedLockBefore()
    {
        // Arrange
        var user = User(400);
        SetupCurrentUser(user);
        _stateService.Setup(x => x.TryMarkLockedAsync(user.Id, Now)).ReturnsAsync(true);
        _stateService.Setup(x => x.TrySetSkipReasonAsync(user.Id, ModuleConstants.SkipReasons.LockRejected)).ReturnsAsync(false);
        _userLockoutService.Setup(x => x.LockAsync(It.IsAny<ApplicationUser>())).ReturnsAsync(IdentityResult.Failed());

        // Act
        var result = await CreateService().LockAsync(user, Policy(), Decision(user), Now);

        // Assert
        Assert.False(result);
        _journalService.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task LockAsync_Should_KeepMarkAndWriteJournal_When_SessionsAreNotTerminated()
    {
        // Arrange
        var user = User(400);
        SetupCurrentUser(user);
        _stateService.Setup(x => x.TryMarkLockedAsync(user.Id, Now)).ReturnsAsync(true);
        _userLockoutService.Setup(x => x.LockAsync(It.IsAny<ApplicationUser>())).ReturnsAsync(IdentityResult.Failed(CommonErrorDescriber.SessionsNotTerminated()));

        // Act
        var result = await CreateService().LockAsync(user, Policy(), Decision(user), Now);

        // Assert
        Assert.True(result);
        _stateService.Verify(x => x.RevertLockAsync(It.IsAny<string>()), Times.Never);
        _journalService.Verify(x => x.AddAsync(It.Is<LockoutJournalEntry>(e => e.EventType == LockoutJournalEventType.Locked && e.Details.Contains("sessions"))), Times.Once);
    }

    [Fact]
    public async Task LockAsync_Should_KeepMarkTerminateSessionsAndWriteJournal_When_LockIsSavedButUserChangedHandlerFails()
    {
        // Arrange
        var user = User(400);
        var lockedUser = User(400);
        lockedUser.Id = user.Id;
        lockedUser.LockoutEnd = DateTimeOffset.MaxValue;
        _userManager.SetupSequence(x => x.FindByIdAsync(user.Id)).ReturnsAsync(user).ReturnsAsync(lockedUser);
        _stateService.Setup(x => x.TryMarkLockedAsync(user.Id, Now)).ReturnsAsync(true);
        _userLockoutService.Setup(x => x.LockAsync(It.IsAny<ApplicationUser>())).ThrowsAsync(new InvalidOperationException());

        // Act
        var result = await CreateService().LockAsync(user, Policy(), Decision(user), Now);

        // Assert
        Assert.True(result);
        _stateService.Verify(x => x.RevertLockAsync(It.IsAny<string>()), Times.Never);
        _journalService.Verify(x => x.AddAsync(It.Is<LockoutJournalEntry>(e => e.EventType == LockoutJournalEventType.Locked && e.UserId == user.Id)), Times.Once);
        _eventPublisher.Verify(x => x.Publish(It.IsAny<UserLockedForInactivityEvent>(), default), Times.Once);
        _userSessionsService.Verify(x => x.TerminateAllUserSessionsOrThrow(user.Id), Times.Once);
    }

    [Fact]
    public async Task LockAsync_Should_JournalOpenSessions_When_SessionsAreNotTerminatedAfterUserChangedHandlerFails()
    {
        // Arrange
        var user = User(400);
        var lockedUser = User(400);
        lockedUser.Id = user.Id;
        lockedUser.LockoutEnd = DateTimeOffset.MaxValue;
        _userManager.SetupSequence(x => x.FindByIdAsync(user.Id)).ReturnsAsync(user).ReturnsAsync(lockedUser);
        _stateService.Setup(x => x.TryMarkLockedAsync(user.Id, Now)).ReturnsAsync(true);
        _userLockoutService.Setup(x => x.LockAsync(It.IsAny<ApplicationUser>())).ThrowsAsync(new InvalidOperationException());
        _userSessionsService.Setup(x => x.TerminateAllUserSessionsOrThrow(user.Id)).ThrowsAsync(new InvalidOperationException());

        // Act
        var result = await CreateService().LockAsync(user, Policy(), Decision(user), Now);

        // Assert
        Assert.True(result);
        _journalService.Verify(x => x.AddAsync(It.Is<LockoutJournalEntry>(e => e.EventType == LockoutJournalEventType.Locked && e.Details.Contains("sessions"))), Times.Once);
    }

    [Fact]
    public async Task LockAsync_Should_DeleteState_When_UserIsDeleted()
    {
        // Arrange
        var user = User(400);
        _stateService.Setup(x => x.TryMarkLockedAsync(user.Id, Now)).ReturnsAsync(true);

        // Act
        var result = await CreateService().LockAsync(user, Policy(), Decision(user), Now);

        // Assert
        Assert.False(result);
        _stateService.Verify(x => x.DeleteAsync(user.Id), Times.Once);
        _userLockoutService.VerifyNoOtherCalls();
        _journalService.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task LockAsync_Should_RevertMarkAndRethrow_When_LockFailsBeforeItIsSaved()
    {
        // Arrange
        var user = User(400);
        SetupCurrentUser(user);
        _stateService.Setup(x => x.TryMarkLockedAsync(user.Id, Now)).ReturnsAsync(true);
        _userLockoutService.Setup(x => x.LockAsync(It.IsAny<ApplicationUser>())).ThrowsAsync(new InvalidOperationException());

        // Act
        var action = () => CreateService().LockAsync(user, Policy(), Decision(user), Now);

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(action);
        _stateService.Verify(x => x.RevertLockAsync(user.Id), Times.Once);
        _journalService.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task LockAsync_Should_KeepLockAndSendNotice_When_JournalEntryFails()
    {
        // Arrange
        var user = User(400);
        SetupCurrentUser(user);
        _stateService.Setup(x => x.TryMarkLockedAsync(user.Id, Now)).ReturnsAsync(true);
        _userLockoutService.Setup(x => x.LockAsync(It.IsAny<ApplicationUser>())).ReturnsAsync(IdentityResult.Success);
        _journalService.Setup(x => x.AddAsync(It.IsAny<LockoutJournalEntry>())).ThrowsAsync(new InvalidOperationException());

        // Act
        var result = await CreateService().LockAsync(user, Policy(), Decision(user), Now);

        // Assert
        Assert.True(result);
        _stateService.Verify(x => x.RevertLockAsync(It.IsAny<string>()), Times.Never);
        _eventPublisher.Verify(x => x.Publish(It.IsAny<UserLockedForInactivityEvent>(), default), Times.Once);
    }

    [Fact]
    public async Task RecordMissingLockAsync_Should_JournalLockWithPeriodAtLockedDateWithoutNotice_When_Called()
    {
        // Arrange
        var user = User(400);

        // Act
        await CreateService().RecordMissingLockAsync(user, Policy(), Now.AddDays(-400), Now.AddDays(-1));

        // Assert
        _journalService.Verify(x => x.AddAsync(It.Is<LockoutJournalEntry>(e => e.EventType == LockoutJournalEventType.Locked && e.UserId == user.Id && e.EventDate == Now.AddDays(-1) && e.InactiveSince == Now.AddDays(-400) && e.PolicyDays == Policy().DaysUntilLock)), Times.Once);
        _eventPublisher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task LockAsync_Should_KeepLock_When_LockedEventFails()
    {
        // Arrange
        var user = User(400);
        SetupCurrentUser(user);
        _stateService.Setup(x => x.TryMarkLockedAsync(user.Id, Now)).ReturnsAsync(true);
        _userLockoutService.Setup(x => x.LockAsync(It.IsAny<ApplicationUser>())).ReturnsAsync(IdentityResult.Success);
        _eventPublisher.Setup(x => x.Publish(It.IsAny<UserLockedForInactivityEvent>(), default)).ThrowsAsync(new InvalidOperationException());

        // Act
        var result = await CreateService().LockAsync(user, Policy(), Decision(user), Now);

        // Assert
        Assert.True(result);
        _stateService.Verify(x => x.RevertLockAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task SkipAsync_Should_WriteJournalOnce_When_SameReasonRepeats()
    {
        // Arrange
        var user = User(400, lockoutEnabled: false);
        _stateService.SetupSequence(x => x.TrySetSkipReasonAsync(user.Id, "LockoutDisabled")).ReturnsAsync(true).ReturnsAsync(false);
        var service = CreateService();

        // Act
        await service.SkipAsync(user, Policy(), Decision(user), "LockoutDisabled", Now);
        await service.SkipAsync(user, Policy(), Decision(user), "LockoutDisabled", Now);

        // Assert
        _journalService.Verify(x => x.AddAsync(It.Is<LockoutJournalEntry>(e => e.EventType == LockoutJournalEventType.Skipped)), Times.Once);
    }

    [Fact]
    public async Task RecordUnlockAsync_Should_StartInactivityPeriodAndWriteJournal_When_UserIsUnlocked()
    {
        // Arrange
        var user = User(400);

        // Act
        await CreateService().RecordUnlockAsync(user, "admin", Now);

        // Assert
        _stateService.Verify(x => x.MarkUnlockedAsync(user.Id, Now), Times.Once);
        _journalService.Verify(x => x.AddAsync(It.Is<LockoutJournalEntry>(e => e.EventType == LockoutJournalEventType.Unlocked && e.Initiator == "admin")), Times.Once);
        _eventPublisher.Verify(x => x.Publish(It.Is<UserInactivityPeriodRestartedEvent>(e => e.Initiator == "admin"), default), Times.Once);
    }

    [Fact]
    public async Task ReconcileLockAsync_Should_RecordUnlockBySystem_When_LockIsJournalled()
    {
        // Arrange
        var user = User(400);
        _journalService.Setup(x => x.IsLockRecordedAsync(user.Id, Now.AddDays(-1))).ReturnsAsync(true);
        _stateService.Setup(x => x.TryMarkUnlockedAsync(user.Id, Now)).ReturnsAsync(true);

        // Act
        await CreateService().ReconcileLockAsync(user, Now.AddDays(-1), Now);

        // Assert
        _journalService.Verify(x => x.AddAsync(It.Is<LockoutJournalEntry>(e => e.EventType == LockoutJournalEventType.Unlocked && e.Initiator == InactivityLockoutService.SystemInitiator)), Times.Once);
    }

    [Fact]
    public async Task ReconcileLockAsync_Should_DoNothing_When_UnlockIsAlreadyRecorded()
    {
        // Arrange
        var user = User(400);
        _journalService.Setup(x => x.IsLockRecordedAsync(user.Id, Now.AddDays(-1))).ReturnsAsync(true);
        _stateService.Setup(x => x.TryMarkUnlockedAsync(user.Id, Now)).ReturnsAsync(false);

        // Act
        await CreateService().ReconcileLockAsync(user, Now.AddDays(-1), Now);

        // Assert
        _journalService.Verify(x => x.AddAsync(It.IsAny<LockoutJournalEntry>()), Times.Never);
        _eventPublisher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ReconcileLockAsync_Should_RevertMarkAndWriteNoJournal_When_LockWasInterrupted()
    {
        // Arrange
        var user = User(400);
        _journalService.Setup(x => x.IsLockRecordedAsync(user.Id, Now.AddDays(-1))).ReturnsAsync(false);

        // Act
        await CreateService().ReconcileLockAsync(user, Now.AddDays(-1), Now);

        // Assert
        _stateService.Verify(x => x.RevertLockAsync(user.Id), Times.Once);
        _stateService.Verify(x => x.TryMarkUnlockedAsync(It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
        _journalService.Verify(x => x.AddAsync(It.IsAny<LockoutJournalEntry>()), Times.Never);
    }

    private ApplicationUser SetupCurrentUser(ApplicationUser user)
    {
        var currentUser = new ApplicationUser
        {
            Id = user.Id,
            UserName = user.UserName,
            Email = user.Email,
            LastLoginDate = user.LastLoginDate,
            CreatedDate = user.CreatedDate,
            LockoutEnabled = true,
        };

        _userManager.Setup(x => x.FindByIdAsync(user.Id)).ReturnsAsync(currentUser);

        return currentUser;
    }

    private InactivityLockoutService CreateService()
    {
        return new InactivityLockoutService(
            _stateService.Object,
            _journalService.Object,
            _eventPublisher.Object,
            ScopedFactory.Of(_userManager.Object),
            ScopedFactory.Of(_userLockoutService.Object),
            ScopedFactory.Of(_userSessionsService.Object),
            NullLogger<InactivityLockoutService>.Instance);
    }
}
