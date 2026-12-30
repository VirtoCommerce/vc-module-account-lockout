using VirtoCommerce.AccountLockout.Core.Models;
using Xunit;

namespace VirtoCommerce.AccountLockout.Tests.Models;

[Trait("Category", "Unit")]
public class InactivityPolicyTests
{
    [Theory]
    [InlineData("7,1", new[] { 7, 1 })]
    [InlineData("1, 7, 7", new[] { 7, 1 })]
    [InlineData("14;3", new[] { 14, 3 })]
    [InlineData("", new int[0])]
    [InlineData(null, new int[0])]
    [InlineData("none", new int[0])]
    [InlineData(" NONE ", new int[0])]
    public void TryParseWarningDays_Should_ReturnDistinctDaysInDescendingOrder_When_ValueIsValid(string value, int[] expected)
    {
        // Act
        var parsed = InactivityPolicy.TryParseWarningDays(value, out var result);

        // Assert
        Assert.True(parsed);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("7,a")]
    [InlineData("seven")]
    public void TryParseWarningDays_Should_ReturnFalse_When_ValueIsNotNumberList(string value)
    {
        // Act
        var parsed = InactivityPolicy.TryParseWarningDays(value, out _);

        // Assert
        Assert.False(parsed);
    }

    [Theory]
    [InlineData(90, new[] { 7, 1 })]
    [InlineData(90, new int[0])]
    public void Validate_Should_AcceptPolicy_When_WarningDaysAreBelowDaysUntilLock(int days, int[] warningDays)
    {
        // Arrange
        var policy = new InactivityPolicy { DaysUntilLock = days, WarningDays = warningDays };

        // Act
        policy.Validate();

        // Assert
        Assert.True(policy.IsValid);
    }

    [Theory]
    [InlineData(0, new int[0])]
    [InlineData(7, new[] { 7 })]
    [InlineData(90, new[] { 0 })]
    [InlineData(InactivityPolicy.MaxDaysUntilLock + 1, new int[0])]
    public void Validate_Should_RejectPolicy_When_ValuesAreOutOfRangeOrContradictEachOther(int days, int[] warningDays)
    {
        // Arrange
        var policy = new InactivityPolicy { DaysUntilLock = days, WarningDays = warningDays };

        // Act
        policy.Validate();

        // Assert
        Assert.False(policy.IsValid);
    }
}
