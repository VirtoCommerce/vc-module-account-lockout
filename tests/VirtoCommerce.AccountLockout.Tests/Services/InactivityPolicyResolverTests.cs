using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Moq;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Data.Services;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Settings;
using Xunit;
using static VirtoCommerce.AccountLockout.Core.ModuleConstants.Settings;

namespace VirtoCommerce.AccountLockout.Tests.Services;

[Trait("Category", "Unit")]
public class InactivityPolicyResolverTests
{
    private const string StoreId = "B2B-store";

    private readonly InactivityPolicySettings _policySettings = new();
    private readonly Dictionary<(string Name, string ObjectId), object> _savedValues = [];

    public InactivityPolicyResolverTests()
    {
        _policySettings.Initialize(["Administrator", "Manager", "Customer", "Partner"]);
    }

    [Fact]
    public async Task ResolveAsync_Should_ReturnDefaultsOfUserType_When_NothingIsSaved()
    {
        // Act
        var policy = await CreateResolver().ResolveAsync("Administrator", null);

        // Assert
        Assert.Equal(InactivityPolicySource.UserType, policy.Source);
        Assert.Equal(InactivityLockoutMode.Lock, policy.Mode);
        Assert.Equal(90, policy.DaysUntilLock);
        Assert.Equal([7, 1], policy.WarningDays);
        Assert.True(policy.IsValid);
    }

    [Fact]
    public async Task ResolveAsync_Should_ReturnDefaultPolicy_When_UserTypeHasNoSettings()
    {
        // Arrange
        _savedValues[(Inactivity.DaysUntilLockName(Inactivity.DefaultPolicyName), null)] = 200;

        // Act
        var policy = await CreateResolver().ResolveAsync("Vendor", null);

        // Assert
        Assert.Equal(InactivityPolicySource.Default, policy.Source);
        Assert.Equal(200, policy.DaysUntilLock);
    }

    [Fact]
    public async Task ResolveAsync_Should_ReturnGlobalPolicy_When_StoreInherits()
    {
        // Arrange
        _savedValues[(Inactivity.ModeName("Customer"), null)] = "NotifyOnly";

        // Act
        var policy = await CreateResolver().ResolveAsync("Customer", StoreId);

        // Assert
        Assert.Equal(InactivityPolicySource.UserType, policy.Source);
        Assert.Equal(InactivityLockoutMode.NotifyOnly, policy.Mode);
        Assert.Equal(365, policy.DaysUntilLock);
    }

    [Fact]
    public async Task ResolveAsync_Should_TakeUnsetStoreValuesFromGlobalPolicy_When_StoreOverridesMode()
    {
        // Arrange
        _savedValues[(Inactivity.WarningDaysName("Customer"), null)] = "14,3";
        _savedValues[(Inactivity.StoreModeName("Customer"), StoreId)] = "Lock";
        _savedValues[(Inactivity.StoreDaysUntilLockName("Customer"), StoreId)] = 30;

        // Act
        var policy = await CreateResolver().ResolveAsync("Customer", StoreId);

        // Assert
        Assert.Equal(InactivityPolicySource.Store, policy.Source);
        Assert.Equal(StoreId, policy.StoreId);
        Assert.Equal(30, policy.DaysUntilLock);
        Assert.Equal([14, 3], policy.WarningDays);
    }

    [Fact]
    public async Task ResolveAsync_Should_ReturnNoWarnings_When_StoreRemovesThem()
    {
        // Arrange
        _savedValues[(Inactivity.StoreModeName("Customer"), StoreId)] = "Lock";
        _savedValues[(Inactivity.StoreWarningDaysName("Customer"), StoreId)] = "none";

        // Act
        var policy = await CreateResolver().ResolveAsync("Customer", StoreId);

        // Assert
        Assert.Empty(policy.WarningDays);
    }

    [Fact]
    public async Task ResolveAsync_Should_ReturnInvalidPolicy_When_ValuesContradictEachOther()
    {
        // Arrange
        _savedValues[(Inactivity.DaysUntilLockName("Customer"), null)] = 5;

        // Act
        var policy = await CreateResolver().ResolveAsync("Customer", null);

        // Assert
        Assert.False(policy.IsValid);
        Assert.False(policy.IsActive);
    }

    [Fact]
    public async Task ResolveAsync_Should_ReturnDefaultPolicy_When_AddedUserTypeHasNoOwnMode()
    {
        // Arrange
        _savedValues[(Inactivity.ModeName(Inactivity.DefaultPolicyName), null)] = "Off";

        // Act
        var policy = await CreateResolver().ResolveAsync("Partner", null);

        // Assert
        Assert.Equal(InactivityPolicySource.Default, policy.Source);
        Assert.Equal(InactivityLockoutMode.Off, policy.Mode);
        Assert.Equal(365, policy.DaysUntilLock);
    }

    [Fact]
    public async Task ResolveAsync_Should_TakeUnsetValuesFromDefaultPolicy_When_AddedUserTypeHasOwnMode()
    {
        // Arrange
        _savedValues[(Inactivity.DaysUntilLockName(Inactivity.DefaultPolicyName), null)] = 200;
        _savedValues[(Inactivity.ModeName("Partner"), null)] = "NotifyOnly";
        _savedValues[(Inactivity.WarningDaysName("Partner"), null)] = "none";

        // Act
        var policy = await CreateResolver().ResolveAsync("Partner", null);

        // Assert
        Assert.Equal(InactivityPolicySource.UserType, policy.Source);
        Assert.Equal(InactivityLockoutMode.NotifyOnly, policy.Mode);
        Assert.Equal(200, policy.DaysUntilLock);
        Assert.Empty(policy.WarningDays);
    }

    [Fact]
    public async Task ResolveAsync_Should_ReturnDefaultPolicyOfStore_When_AddedUserTypeHasNoOwnMode()
    {
        // Arrange
        _savedValues[(Inactivity.StoreModeName(Inactivity.DefaultPolicyName), StoreId)] = "Off";

        // Act
        var policy = await CreateResolver().ResolveAsync("Partner", StoreId);

        // Assert
        Assert.Equal(InactivityPolicySource.Store, policy.Source);
        Assert.Equal(InactivityLockoutMode.Off, policy.Mode);
    }

    [Fact]
    public async Task ResolveAsync_Should_IgnoreDefaultPolicyOfStore_When_AddedUserTypeHasOwnMode()
    {
        // Arrange
        _savedValues[(Inactivity.StoreModeName(Inactivity.DefaultPolicyName), StoreId)] = "Off";
        _savedValues[(Inactivity.ModeName("Partner"), null)] = "Lock";

        // Act
        var policy = await CreateResolver().ResolveAsync("Partner", StoreId);

        // Assert
        Assert.Equal(InactivityPolicySource.UserType, policy.Source);
        Assert.Equal(InactivityLockoutMode.Lock, policy.Mode);
    }

    [Fact]
    public async Task ResolveAsync_Should_ReadSettingsOfRegisteredType_When_TypeOfUserDiffersInCase()
    {
        // Arrange
        _savedValues[(Inactivity.ModeName("Customer"), null)] = "Off";

        // Act
        var policy = await CreateResolver().ResolveAsync("customer", null);

        // Assert
        Assert.Equal(InactivityPolicySource.UserType, policy.Source);
        Assert.Equal(InactivityLockoutMode.Off, policy.Mode);
    }

    [Fact]
    public async Task ResolveAsync_Should_UseAdministratorPolicy_When_UserIsAdministratorOfOtherType()
    {
        // Arrange
        var user = new ApplicationUser { UserType = "Customer", IsAdministrator = true };

        // Act
        var policy = await CreateResolver().ResolveAsync(user);

        // Assert
        Assert.Equal("Administrator", policy.UserType);
        Assert.Equal(90, policy.DaysUntilLock);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task ResolveAsync_Should_UseCustomerPolicy_When_UserHasNoType(string userType)
    {
        // Arrange
        _savedValues[(Inactivity.DaysUntilLockName("Customer"), null)] = 200;
        var user = new ApplicationUser { UserType = userType };

        // Act
        var policy = await CreateResolver().ResolveAsync(user);

        // Assert
        Assert.Equal("Customer", policy.UserType);
        Assert.Equal(200, policy.DaysUntilLock);
    }

    private InactivityPolicyResolver CreateResolver()
    {
        var descriptors = _policySettings.GlobalSettings.Concat(_policySettings.StoreSettings).ToDictionary(x => x.Name);
        var settingsManager = new Mock<ISettingsManager>();

        settingsManager
            .Setup(x => x.GetObjectSettingsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync((IEnumerable<string> names, string objectType, string objectId) => names
                .Select(name => new ObjectSettingEntry(descriptors[name])
                {
                    ObjectType = objectType,
                    ObjectId = objectId,
                    Value = _savedValues.GetValueOrDefault((name, objectId)),
                })
                .ToList());

        return new InactivityPolicyResolver(settingsManager.Object, _policySettings);
    }
}
