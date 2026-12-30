using System;
using VirtoCommerce.AccountLockout.Core;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Data.Services;
using Xunit;
using static VirtoCommerce.AccountLockout.Tests.TestData;

namespace VirtoCommerce.AccountLockout.Tests.Services;

[Trait("Category", "Unit")]
public class InactivityEvaluatorTests
{
    [Fact]
    public void Evaluate_Should_DoNothing_When_UserIsActive()
    {
        // Act
        var decision = InactivityEvaluator.Evaluate(User(10), null, Policy(), Now);

        // Assert
        Assert.Equal(InactivityAction.None, decision.Action);
        Assert.Equal(80, decision.DaysLeft);
    }

    [Theory]
    [InlineData(83, 7)]
    [InlineData(87, 7)]
    [InlineData(89, 1)]
    public void Evaluate_Should_WarnWithSmallestDueDay_When_NoWarningWasSent(int daysSinceSignIn, int expectedWarningDay)
    {
        // Act
        var decision = InactivityEvaluator.Evaluate(User(daysSinceSignIn), null, Policy(), Now);

        // Assert
        Assert.Equal(InactivityAction.Warn, decision.Action);
        Assert.Equal(expectedWarningDay, decision.WarningDay);
        Assert.Null(decision.PreviousWarningDay);
    }

    [Fact]
    public void Evaluate_Should_WaitForNextWarningDay_When_FirstWarningWasSent()
    {
        // Arrange
        var state = new UserInactivityState { WarningDay = 7, WarningDate = Now.AddDays(-6) };

        // Act
        var decision = InactivityEvaluator.Evaluate(User(85), state, Policy(), Now);

        // Assert
        Assert.Equal(InactivityAction.None, decision.Action);
    }

    [Fact]
    public void Evaluate_Should_ClearWarningAndWarnAgain_When_DaysUntilLockWereIncreased()
    {
        // Arrange
        var state = new UserInactivityState { WarningDay = 1, WarningDate = Now.AddDays(-1) };

        // Act
        var decision = InactivityEvaluator.Evaluate(User(175), state, Policy(days: 180), Now);

        // Assert
        Assert.True(decision.ClearWarning);
        Assert.Equal(InactivityAction.Warn, decision.Action);
        Assert.Equal(7, decision.WarningDay);
        Assert.Null(decision.PreviousWarningDay);
    }

    [Fact]
    public void Evaluate_Should_WarnWithNextWarningDay_When_NextWarningDayCame()
    {
        // Arrange
        var state = new UserInactivityState { WarningDay = 7, WarningDate = Now.AddDays(-6) };

        // Act
        var decision = InactivityEvaluator.Evaluate(User(89), state, Policy(), Now);

        // Assert
        Assert.Equal(InactivityAction.Warn, decision.Action);
        Assert.Equal(1, decision.WarningDay);
        Assert.Equal(7, decision.PreviousWarningDay);
        Assert.Equal(state.WarningDate, decision.PreviousWarningDate);
    }

    [Fact]
    public void Evaluate_Should_NotWarnAgain_When_LastWarningWasSent()
    {
        // Arrange
        var state = new UserInactivityState { WarningDay = 1, WarningDate = Now.AddHours(-1) };

        // Act
        var decision = InactivityEvaluator.Evaluate(User(89), state, Policy(), Now);

        // Assert
        Assert.Equal(InactivityAction.None, decision.Action);
    }

    [Fact]
    public void Evaluate_Should_LockWithoutWarning_When_UserIsPastLimitInModeLock()
    {
        // Act
        var decision = InactivityEvaluator.Evaluate(User(400), null, Policy(), Now);

        // Assert
        Assert.Equal(InactivityAction.Lock, decision.Action);
        Assert.Equal(Now.AddDays(-400), decision.InactiveSince);
    }

    [Fact]
    public void Evaluate_Should_NotLock_When_UserIsPastLimitInModeNotifyOnly()
    {
        // Act
        var decision = InactivityEvaluator.Evaluate(User(400), null, Policy(InactivityLockoutMode.NotifyOnly), Now);

        // Assert
        Assert.Equal(InactivityAction.None, decision.Action);
    }

    [Fact]
    public void Evaluate_Should_Warn_When_ModeIsNotifyOnly()
    {
        // Act
        var decision = InactivityEvaluator.Evaluate(User(83), null, Policy(InactivityLockoutMode.NotifyOnly), Now);

        // Assert
        Assert.Equal(InactivityAction.Warn, decision.Action);
    }

    [Fact]
    public void Evaluate_Should_DoNothing_When_ModeIsOff()
    {
        // Act
        var decision = InactivityEvaluator.Evaluate(User(400), null, Policy(InactivityLockoutMode.Off), Now);

        // Assert
        Assert.Equal(InactivityAction.None, decision.Action);
    }

    [Fact]
    public void Evaluate_Should_DoNothing_When_PolicyContradictsItself()
    {
        // Arrange
        var policy = Policy(days: 5, warningDays: [7]);

        // Act
        var decision = InactivityEvaluator.Evaluate(User(400), null, policy, Now);

        // Assert
        Assert.False(policy.IsValid);
        Assert.Equal(InactivityAction.None, decision.Action);
    }

    [Fact]
    public void Evaluate_Should_CountFromCreation_When_UserNeverSignedIn()
    {
        // Arrange
        var user = User(0);
        user.LastLoginDate = null;
        user.CreatedDate = Now.AddDays(-91);

        // Act
        var decision = InactivityEvaluator.Evaluate(user, null, Policy(), Now);

        // Assert
        Assert.Equal(InactivityAction.Lock, decision.Action);
        Assert.Equal(user.CreatedDate, decision.InactiveSince);
    }

    [Fact]
    public void Evaluate_Should_StartPeriodAgain_When_AdministratorUnlockedUser()
    {
        // Arrange
        var state = new UserInactivityState { UnlockedDate = Now.AddDays(-10) };

        // Act
        var decision = InactivityEvaluator.Evaluate(User(400), state, Policy(), Now);

        // Assert
        Assert.Equal(InactivityAction.None, decision.Action);
        Assert.Equal(state.UnlockedDate, decision.InactiveSince);
    }

    [Fact]
    public void Evaluate_Should_ClearWarning_When_UserSignedInAfterIt()
    {
        // Arrange
        var state = new UserInactivityState { WarningDay = 1, WarningDate = Now.AddDays(-20) };

        // Act
        var decision = InactivityEvaluator.Evaluate(User(5), state, Policy(), Now);

        // Assert
        Assert.True(decision.ClearWarning);
        Assert.Equal(InactivityAction.None, decision.Action);
    }

    [Fact]
    public void Evaluate_Should_WarnFromFirstDayAgain_When_WarningIsOlderThanLastSignIn()
    {
        // Arrange
        var state = new UserInactivityState { WarningDay = 1, WarningDate = Now.AddDays(-200) };

        // Act
        var decision = InactivityEvaluator.Evaluate(User(84), state, Policy(), Now);

        // Assert
        Assert.True(decision.ClearWarning);
        Assert.Equal(InactivityAction.Warn, decision.Action);
        Assert.Equal(7, decision.WarningDay);
        Assert.Null(decision.PreviousWarningDay);
    }

    [Fact]
    public void Evaluate_Should_Skip_When_LockoutIsDisabled()
    {
        // Act
        var decision = InactivityEvaluator.Evaluate(User(400, lockoutEnabled: false), null, Policy(), Now);

        // Assert
        Assert.Equal(InactivityAction.Skip, decision.Action);
    }

    [Fact]
    public void Evaluate_Should_ClearSkipReason_When_LockoutIsEnabledAgain()
    {
        // Arrange
        var state = new UserInactivityState { SkipReason = "LockoutDisabled" };

        // Act
        var decision = InactivityEvaluator.Evaluate(User(10), state, Policy(), Now);

        // Assert
        Assert.True(decision.ClearSkipReason);
    }

    [Theory]
    [InlineData(400, false)]
    [InlineData(10, true)]
    public void Evaluate_Should_KeepRejectedLockReasonOnlyWhileLockIsDue_When_PlatformRefusedLock(int daysSinceSignIn, bool expected)
    {
        // Arrange
        var state = new UserInactivityState { SkipReason = ModuleConstants.SkipReasons.LockRejected };

        // Act
        var decision = InactivityEvaluator.Evaluate(User(daysSinceSignIn), state, Policy(), Now);

        // Assert
        Assert.Equal(expected, decision.ClearSkipReason);
    }

    [Fact]
    public void Evaluate_Should_TreatUserAsNotLocked_When_LockoutIsDisabledWithLockoutEnd()
    {
        // Arrange
        var user = User(400, lockoutEnabled: false);
        user.LockoutEnd = DateTimeOffset.MaxValue;
        var state = new UserInactivityState { UserId = user.Id, LockedDate = Now.AddDays(-1) };

        // Act
        var decision = InactivityEvaluator.Evaluate(user, state, Policy(), Now);

        // Assert
        Assert.Equal(InactivityAction.ReconcileLock, decision.Action);
    }

    [Fact]
    public void Evaluate_Should_DoNothing_When_UserIsAlreadyLocked()
    {
        // Arrange
        var user = User(400);
        user.LockoutEnd = DateTimeOffset.MaxValue;

        // Act
        var decision = InactivityEvaluator.Evaluate(user, null, Policy(), Now);

        // Assert
        Assert.Equal(InactivityAction.None, decision.Action);
    }

    [Fact]
    public void Evaluate_Should_ReconcileLock_When_UserMarkedLockedIsNotLocked()
    {
        // Arrange
        var state = new UserInactivityState { LockedDate = Now.AddDays(-3) };

        // Act
        var decision = InactivityEvaluator.Evaluate(User(400), state, Policy(), Now);

        // Assert
        Assert.Equal(InactivityAction.ReconcileLock, decision.Action);
    }

    [Theory]
    [InlineData(85, InactivityAction.None)]
    [InlineData(95, InactivityAction.Lock)]
    public void Evaluate_Should_LockWithoutWarning_When_UserHasNoEmail(int daysSinceSignIn, InactivityAction expectedAction)
    {
        // Act
        var decision = InactivityEvaluator.Evaluate(User(daysSinceSignIn, email: null), null, Policy(), Now);

        // Assert
        Assert.Equal(expectedAction, decision.Action);
    }

    [Theory]
    [InlineData(89, InactivityAction.None)]
    [InlineData(90, InactivityAction.Lock)]
    public void Evaluate_Should_LockOnSchedule_When_PolicyHasNoWarningDays(int daysSinceSignIn, InactivityAction expectedAction)
    {
        // Act
        var decision = InactivityEvaluator.Evaluate(User(daysSinceSignIn), null, Policy(warningDays: []), Now);

        // Assert
        Assert.Equal(expectedAction, decision.Action);
    }
}
