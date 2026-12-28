using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Settings;
using VirtoCommerce.StoreModule.Core.Model;
using static VirtoCommerce.AccountLockout.Core.ModuleConstants.Settings;

namespace VirtoCommerce.AccountLockout.Data.Services;

public class InactivityPolicyResolver(ISettingsManager settingsManager, IInactivityPolicySettings policySettings) : IInactivityPolicyResolver
{
    public virtual async Task<InactivityPolicy> ResolveAsync(string userType, string storeId)
    {
        var settingsKey = policySettings.HasUserType(userType) ? userType : Inactivity.DefaultPolicyName;

        var policy = new InactivityPolicy
        {
            UserType = userType,
            Source = settingsKey == Inactivity.DefaultPolicyName ? InactivityPolicySource.Default : InactivityPolicySource.UserType,
        };

        var global = await GetValuesAsync([Inactivity.ModeName(settingsKey), Inactivity.DaysUntilLockName(settingsKey), Inactivity.WarningDaysName(settingsKey)]);

        var modeValue = global[0];
        var daysValue = global[1];
        var warningDaysValue = global[2];

        if (!string.IsNullOrEmpty(storeId))
        {
            var store = await GetValuesAsync([Inactivity.StoreModeName(settingsKey), Inactivity.StoreDaysUntilLockName(settingsKey), Inactivity.StoreWarningDaysName(settingsKey)], nameof(Store), storeId);
            var storeMode = store[0]?.ToString();

            if (!string.IsNullOrEmpty(storeMode) && !storeMode.EqualsIgnoreCase(InactivityPolicySettings.InheritMode))
            {
                policy.Source = InactivityPolicySource.Store;
                policy.StoreId = storeId;
                modeValue = storeMode;
                daysValue = IsEmpty(store[1]) ? daysValue : store[1];
                warningDaysValue = IsEmpty(store[2]) ? warningDaysValue : store[2];
            }
        }

        Apply(policy, modeValue, daysValue, warningDaysValue);

        return policy;
    }

    protected virtual void Apply(InactivityPolicy policy, object modeValue, object daysValue, object warningDaysValue)
    {
        if (!Enum.TryParse<InactivityLockoutMode>(modeValue?.ToString(), ignoreCase: true, out var mode))
        {
            policy.ValidationError = $"Unknown mode '{modeValue}'";
            return;
        }

        policy.Mode = mode;

        if (!TryConvertToInt(daysValue, out var days))
        {
            policy.ValidationError = $"Days until lock '{daysValue}' is not a number";
            return;
        }

        policy.DaysUntilLock = days;

        if (!InactivityPolicy.TryParseWarningDays(warningDaysValue?.ToString(), out var warningDays))
        {
            policy.ValidationError = $"Warning days '{warningDaysValue}' is not a list of numbers";
            return;
        }

        policy.WarningDays = warningDays;
        policy.Validate();
    }

    protected virtual async Task<IList<object>> GetValuesAsync(IList<string> names, string objectType = null, string objectId = null)
    {
        var entries = (await settingsManager.GetObjectSettingsAsync(names, objectType, objectId))
            .ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);

        return names
            .Select(name => entries.TryGetValue(name, out var entry) ? entry.Value ?? entry.DefaultValue : null)
            .ToList();
    }

    private static bool IsEmpty(object value)
    {
        return value == null || value is string text && string.IsNullOrWhiteSpace(text);
    }

    private static bool TryConvertToInt(object value, out int result)
    {
        switch (value)
        {
            case int intValue:
                result = intValue;
                return true;
            case long longValue when longValue is >= int.MinValue and <= int.MaxValue:
                result = (int)longValue;
                return true;
            case decimal decimalValue when decimalValue == Math.Truncate(decimalValue) && decimalValue is >= int.MinValue and <= int.MaxValue:
                result = (int)decimalValue;
                return true;
            case string text:
                return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
            default:
                result = 0;
                return false;
        }
    }
}
