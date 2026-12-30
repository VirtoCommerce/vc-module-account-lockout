using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.AccountLockout.Data.Handlers;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Security.Events;
using Xunit;
using static VirtoCommerce.AccountLockout.Tests.TestData;

namespace VirtoCommerce.AccountLockout.Tests.Handlers;

[Trait("Category", "Unit")]
public class PlatformUserChangedEventHandlerTests
{
    private readonly Mock<IInactivityLockoutService> _lockoutService = new();
    private readonly Mock<IUserInactivityStateService> _stateService = new();

    [Fact]
    public async Task Handle_Should_RecordUnlockWithCurrentUserAsInitiator_When_UserIsUnlocked()
    {
        // Arrange
        var (oldUser, newUser) = CreateChange(DateTimeOffset.MaxValue, DateTimeOffset.MinValue);

        // Act
        await CreateHandler().Handle(CreateEvent(newUser, oldUser));

        // Assert
        _lockoutService.Verify(x => x.RecordUnlockAsync(newUser, "admin", Now), Times.Once);
    }

    [Fact]
    public async Task Handle_Should_DoNothing_When_UserIsLocked()
    {
        // Arrange
        var (oldUser, newUser) = CreateChange(null, DateTimeOffset.MaxValue);

        // Act
        await CreateHandler().Handle(CreateEvent(newUser, oldUser));

        // Assert
        _lockoutService.VerifyNoOtherCalls();
        _stateService.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_Should_DeleteState_When_UserIsDeleted()
    {
        // Arrange
        var user = User(10);
        var message = new UserChangedEvent([new GenericChangedEntry<ApplicationUser>(user, EntryState.Deleted)]);

        // Act
        await CreateHandler().Handle(message);

        // Assert
        _stateService.Verify(x => x.DeleteAsync(user.Id), Times.Once);
    }

    [Fact]
    public async Task Handle_Should_NotFailPlatformRequest_When_RecordingUnlockFails()
    {
        // Arrange
        var (oldUser, newUser) = CreateChange(DateTimeOffset.MaxValue, DateTimeOffset.MinValue);
        _lockoutService.Setup(x => x.RecordUnlockAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>(), It.IsAny<DateTime>())).ThrowsAsync(new InvalidOperationException());

        // Act
        var exception = await Record.ExceptionAsync(() => CreateHandler().Handle(CreateEvent(newUser, oldUser)));

        // Assert
        Assert.Null(exception);
    }

    private static (ApplicationUser OldUser, ApplicationUser NewUser) CreateChange(DateTimeOffset? oldLockoutEnd, DateTimeOffset? newLockoutEnd)
    {
        var oldUser = User(400);
        oldUser.LockoutEnd = oldLockoutEnd;

        var newUser = User(400);
        newUser.Id = oldUser.Id;
        newUser.LockoutEnd = newLockoutEnd;

        return (oldUser, newUser);
    }

    private static UserChangedEvent CreateEvent(ApplicationUser newUser, ApplicationUser oldUser)
    {
        return new UserChangedEvent([new GenericChangedEntry<ApplicationUser>(newUser, oldUser, EntryState.Modified)]);
    }

    private PlatformUserChangedEventHandler CreateHandler()
    {
        var userNameResolver = Mock.Of<IUserNameResolver>(x => x.GetCurrentUserName() == "admin");

        return new PlatformUserChangedEventHandler(
            _lockoutService.Object,
            _stateService.Object,
            ScopedFactory.Of(userNameResolver),
            new TestTimeProvider(Now),
            NullLogger<PlatformUserChangedEventHandler>.Instance);
    }
}
