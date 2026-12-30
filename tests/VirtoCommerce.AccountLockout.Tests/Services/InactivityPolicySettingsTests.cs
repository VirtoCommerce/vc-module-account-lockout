using System.Linq;
using VirtoCommerce.AccountLockout.Data.Services;
using Xunit;
using static VirtoCommerce.AccountLockout.Core.ModuleConstants.Settings;

namespace VirtoCommerce.AccountLockout.Tests.Services;

[Trait("Category", "Unit")]
public class InactivityPolicySettingsTests
{
    [Fact]
    public void Initialize_Should_CreateThreeSettingsPerTypeAndDefaultPolicy_When_TypeIsRepeated()
    {
        // Arrange
        var settings = Create();

        // Act
        settings.Initialize(["Administrator", "Manager", "Customer", "Vendor", "customer"]);

        // Assert
        Assert.Equal("Vendor", settings.GetPolicyName("vendor"));
        Assert.Equal(5 * 3, settings.GlobalSettings.Count);
        Assert.Equal(5 * 3, settings.StoreSettings.Count);
        Assert.Contains(settings.GlobalSettings, x => x.Name == Inactivity.ModeName(Inactivity.DefaultPolicyName));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Partner")]
    public void GetPolicyName_Should_ReturnDefaultPolicy_When_TypeIsNotRegistered(string userType)
    {
        // Arrange
        var settings = Create();
        settings.Initialize(["Administrator", "Customer"]);

        // Act
        var policyName = settings.GetPolicyName(userType);

        // Assert
        Assert.Equal(Inactivity.DefaultPolicyName, policyName);
    }

    [Theory]
    [InlineData("Administrator", 90)]
    [InlineData("Manager", 90)]
    [InlineData("Customer", 365)]
    [InlineData(Inactivity.DefaultPolicyName, 365)]
    public void Initialize_Should_SetDefaultDaysUntilLock_When_TypeDoesNotInherit(string userType, int expectedDays)
    {
        // Arrange
        var settings = Create();

        // Act
        settings.Initialize(["Administrator", "Manager", "Customer", "Vendor"]);

        // Assert
        Assert.Equal(expectedDays, DefaultOf(settings, Inactivity.DaysUntilLockName(userType)));
    }

    [Fact]
    public void Initialize_Should_SetModeLockAndWarningDaysSevenAndOne_When_TypeIsBuiltIn()
    {
        // Arrange
        var settings = Create();

        // Act
        settings.Initialize(["Customer"]);

        // Assert
        Assert.Equal("Lock", DefaultOf(settings, Inactivity.ModeName("Customer")));
        Assert.Equal("7,1", DefaultOf(settings, Inactivity.WarningDaysName("Customer")));
    }

    [Fact]
    public void Initialize_Should_MakeStoreSettingsInheritGlobalPolicy_When_TypeIsBuiltIn()
    {
        // Arrange
        var settings = Create();

        // Act
        settings.Initialize(["Customer"]);

        // Assert
        Assert.Equal(InactivityPolicySettings.InheritMode, settings.StoreSettings.Single(x => x.Name == Inactivity.StoreModeName("Customer")).DefaultValue);
        Assert.Null(settings.StoreSettings.Single(x => x.Name == Inactivity.StoreDaysUntilLockName("Customer")).DefaultValue);
        Assert.Null(settings.StoreSettings.Single(x => x.Name == Inactivity.StoreWarningDaysName("Customer")).DefaultValue);
    }

    [Fact]
    public void Initialize_Should_MakeTypeInheritDefaultPolicy_When_TypeIsNotBuiltIn()
    {
        // Arrange
        var settings = Create();

        // Act
        settings.Initialize(["Customer", "Vendor"]);

        // Assert
        var mode = settings.GlobalSettings.Single(x => x.Name == Inactivity.ModeName("Vendor"));
        Assert.Equal(InactivityPolicySettings.InheritMode, mode.DefaultValue);
        Assert.Contains(InactivityPolicySettings.InheritMode, mode.AllowedValues);
        Assert.Null(DefaultOf(settings, Inactivity.DaysUntilLockName("Vendor")));
        Assert.Null(DefaultOf(settings, Inactivity.WarningDaysName("Vendor")));
        Assert.DoesNotContain(InactivityPolicySettings.InheritMode, settings.GlobalSettings.Single(x => x.Name == Inactivity.ModeName("Customer")).AllowedValues);
    }

    private static InactivityPolicySettings Create()
    {
        return new InactivityPolicySettings();
    }

    private static object DefaultOf(InactivityPolicySettings settings, string name)
    {
        return settings.GlobalSettings.Single(x => x.Name == name).DefaultValue;
    }
}
