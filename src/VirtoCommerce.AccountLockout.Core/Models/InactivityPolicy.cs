using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace VirtoCommerce.AccountLockout.Core.Models;

public class InactivityPolicy
{
    public const int MaxDaysUntilLock = 36500;

    public string UserType { get; set; }

    public string StoreId { get; set; }

    public InactivityPolicySource Source { get; set; }

    public InactivityLockoutMode Mode { get; set; }

    public int DaysUntilLock { get; set; }

    public IList<int> WarningDays { get; set; } = [];

    public string ValidationError { get; set; }

    public bool IsValid => ValidationError == null;

    public bool IsActive => IsValid && Mode != InactivityLockoutMode.Off;

    public virtual void Validate()
    {
        ValidationError = null;

        if (DaysUntilLock is <= 0 or > MaxDaysUntilLock)
        {
            ValidationError = $"Days until lock must be from 1 to {MaxDaysUntilLock}, but is {DaysUntilLock}";
        }
        else if (WarningDays.Any(x => x <= 0))
        {
            ValidationError = "Warning days must be positive";
        }
        else if (WarningDays.Any(x => x >= DaysUntilLock))
        {
            ValidationError = $"Warning days must be smaller than the days until lock ({DaysUntilLock})";
        }
    }

    public static bool TryParseWarningDays(string value, out IList<int> warningDays)
    {
        warningDays = [];

        if (string.IsNullOrWhiteSpace(value) || value.Trim().Equals(ModuleConstants.Settings.Inactivity.NoWarnings, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var result = new List<int>();

        foreach (var part in value.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var day))
            {
                return false;
            }

            result.Add(day);
        }

        warningDays = result.Distinct().OrderByDescending(x => x).ToList();

        return true;
    }
}
