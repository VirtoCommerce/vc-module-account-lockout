using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VirtoCommerce.AccountLockout.Core.Events;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Data.Jobs;
using VirtoCommerce.AccountLockout.Data.Services;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.DistributedLock;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Jobs;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Settings;
using Xunit;
using static VirtoCommerce.AccountLockout.Tests.TestData;

namespace VirtoCommerce.AccountLockout.Tests.Data;

[Trait("Category", "Unit")]
public class AccountLockoutJobTests : SecurityDatabaseTestsBase
{
    private readonly Mock<IDistributedLock> _distributedLock = new();
    private readonly Mock<IEventPublisher> _eventPublisher = new();
    private readonly Mock<IUserLockoutService> _userLockoutService = new();
    private readonly Mock<UserManager<ApplicationUser>> _userManager;
    private readonly List<ApplicationUser> _users = [];

    public AccountLockoutJobTests()
    {
        _userManager = CreateUserManager();
        _userManager.Setup(x => x.FindByIdAsync(It.IsAny<string>())).ReturnsAsync((string id) => _users.Single(x => x.Id == id));
        _userLockoutService
            .Setup(x => x.LockAsync(It.IsAny<ApplicationUser>()))
            .Returns((ApplicationUser user) => LockAsync(user));
        _distributedLock
            .Setup(x => x.TryAcquireAsync(AccountLockoutJob.LockResource, It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<IDistributedLockHandle>());
    }

    [Fact]
    public async Task Execute_Should_WarnAndLockOnce_When_JobRunsTwice()
    {
        // Arrange
        var overdueUser = await AddUserAsync(400);
        var warnedUser = await AddUserAsync(360);
        var activeUser = await AddUserAsync(10);
        var job = CreateJob();

        // Act
        await job.Execute(new AccountLockoutJobPayload(), Mock.Of<IJobExecutionContext>(), TestContext.Current.CancellationToken);
        await job.Execute(new AccountLockoutJobPayload(), Mock.Of<IJobExecutionContext>(), TestContext.Current.CancellationToken);

        // Assert
        _userLockoutService.Verify(x => x.LockAsync(overdueUser), Times.Once);
        _eventPublisher.Verify(x => x.Publish(It.Is<UserInactivityWarnedEvent>(e => e.User.Id == warnedUser.Id && e.WarningDay == 7), default), Times.Once);
        _eventPublisher.Verify(x => x.Publish(It.Is<UserLockedForInactivityEvent>(e => e.User == overdueUser), default), Times.Once);

        var journal = await new LockoutJournalSearchService(CreateRepository).SearchAsync(new LockoutJournalSearchCriteria { Take = 10 });
        Assert.Equal(2, journal.TotalCount);
        Assert.Contains(journal.Results, x => x.UserId == overdueUser.Id && x.EventType == LockoutJournalEventType.Locked);
        Assert.Contains(journal.Results, x => x.UserId == warnedUser.Id && x.EventType == LockoutJournalEventType.WarningSent);
        Assert.DoesNotContain(journal.Results, x => x.UserId == activeUser.Id);
    }

    [Fact]
    public async Task Execute_Should_SkipRun_When_PreviousRunHoldsLock()
    {
        // Arrange
        var overdueUser = await AddUserAsync(400);
        _distributedLock
            .Setup(x => x.TryAcquireAsync(AccountLockoutJob.LockResource, It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IDistributedLockHandle)null);

        // Act
        await CreateJob().Execute(new AccountLockoutJobPayload(), Mock.Of<IJobExecutionContext>(), TestContext.Current.CancellationToken);

        // Assert
        _userLockoutService.Verify(x => x.LockAsync(overdueUser), Times.Never);
    }

    [Fact]
    public async Task Execute_Should_LockUserOnNextRun_When_PreviousRunStoppedBeforeLock()
    {
        // Arrange
        var user = await AddUserAsync(400);
        var stateService = new UserInactivityStateService(CreateRepository);
        await stateService.TryMarkLockedAsync(user.Id, Now.AddDays(-1));

        // Act
        await CreateJob().Execute(new AccountLockoutJobPayload(), Mock.Of<IJobExecutionContext>(), TestContext.Current.CancellationToken);
        var stateAfterFirstRun = (await stateService.GetByUserIdsAsync([user.Id]))[user.Id];
        await CreateJob().Execute(new AccountLockoutJobPayload(), Mock.Of<IJobExecutionContext>(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(stateAfterFirstRun.LockedDate);
        Assert.Null(stateAfterFirstRun.UnlockedDate);
        _userLockoutService.Verify(x => x.LockAsync(user), Times.Once);
        var journal = await new LockoutJournalSearchService(CreateRepository).SearchAsync(new LockoutJournalSearchCriteria { UserId = user.Id, Take = 10 });
        Assert.Equal(LockoutJournalEventType.Locked, Assert.Single(journal.Results).EventType);
    }

    [Fact]
    public async Task Execute_Should_CheckEveryUser_When_UsersTakeSeveralPages()
    {
        // Arrange
        for (var i = 0; i < AccountLockoutJob.PageSize + 1; i++)
        {
            await AddUserAsync(400);
        }

        // Act
        await CreateJob().Execute(new AccountLockoutJobPayload(), Mock.Of<IJobExecutionContext>(), TestContext.Current.CancellationToken);

        // Assert
        _userLockoutService.Verify(x => x.LockAsync(It.IsAny<ApplicationUser>()), Times.Exactly(AccountLockoutJob.PageSize + 1));
    }

    [Fact]
    public async Task Execute_Should_JournalLockOnceWithoutNotice_When_LockWasNotJournalled()
    {
        // Arrange
        var user = await AddUserAsync(400);
        await LockAsync(user);
        await new UserInactivityStateService(CreateRepository).TryMarkLockedAsync(user.Id, Now.AddDays(-1));

        // Act
        await CreateJob().Execute(new AccountLockoutJobPayload(), Mock.Of<IJobExecutionContext>(), TestContext.Current.CancellationToken);
        await CreateJob().Execute(new AccountLockoutJobPayload(), Mock.Of<IJobExecutionContext>(), TestContext.Current.CancellationToken);

        // Assert
        var journal = await new LockoutJournalSearchService(CreateRepository).SearchAsync(new LockoutJournalSearchCriteria { UserId = user.Id, Take = 10 });
        var entry = Assert.Single(journal.Results);
        Assert.Equal(LockoutJournalEventType.Locked, entry.EventType);
        Assert.Equal(Now.AddDays(-1), entry.EventDate);
        Assert.Equal(user.LastLoginDate, entry.InactiveSince);
        Assert.NotNull(entry.PolicyDays);
        _eventPublisher.Verify(x => x.Publish(It.IsAny<UserLockedForInactivityEvent>(), default), Times.Never);
    }

    private async Task<ApplicationUser> AddUserAsync(int daysSinceSignIn)
    {
        var user = User(daysSinceSignIn);
        user.UserName = user.Id;
        await SaveUserAsync(user);
        _users.Add(user);

        return user;
    }

    private async Task<IdentityResult> LockAsync(ApplicationUser user)
    {
        user.LockoutEnd = DateTimeOffset.MaxValue;
        await SetLockoutEndAsync(user.Id, user.LockoutEnd);

        return IdentityResult.Success;
    }

    private AccountLockoutJob CreateJob()
    {
        var stateService = new UserInactivityStateService(CreateRepository);
        var lockoutService = new InactivityLockoutService(
            stateService,
            new LockoutJournalService(CreateRepository),
            _eventPublisher.Object,
            ScopedFactory.Of(_userManager.Object),
            ScopedFactory.Of(_userLockoutService.Object),
            ScopedFactory.Of(Mock.Of<IUserSessionsService>()),
            NullLogger<InactivityLockoutService>.Instance);
        var rule = new InactivityLockoutRule(CreatePolicyResolver(), stateService, lockoutService, new LockoutJournalService(CreateRepository), NullLogger<InactivityLockoutRule>.Instance);

        return new AccountLockoutJob(ScopedFactory.Of(_userManager.Object), [rule], _distributedLock.Object, new TestTimeProvider(Now), NullLogger<AccountLockoutJob>.Instance);
    }

    private static InactivityPolicyResolver CreatePolicyResolver()
    {
        var policySettings = new InactivityPolicySettings();
        policySettings.Initialize(["Administrator", "Manager", "Customer"]);

        var descriptors = policySettings.GlobalSettings.Concat(policySettings.StoreSettings).ToDictionary(x => x.Name);
        var settingsManager = new Mock<ISettingsManager>();
        settingsManager
            .Setup(x => x.GetObjectSettingsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync((IEnumerable<string> names, string objectType, string objectId) => names
                .Select(name => new ObjectSettingEntry(descriptors[name]) { ObjectType = objectType, ObjectId = objectId })
                .ToList());

        return new InactivityPolicyResolver(settingsManager.Object, policySettings);
    }
}
