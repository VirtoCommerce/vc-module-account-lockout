using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Settings;
using VirtoCommerce.StoreModule.Core.Model;
using static VirtoCommerce.AccountLockout.Core.ModuleConstants.Settings;

namespace VirtoCommerce.AccountLockout.Data.Services;

public class InactivityPolicyResolver(ISettingsManager settingsManager, IInactivityPolicySettings policySettings) : IInactivityPolicyResolver
{
    public virtual Task<InactivityPolicy> ResolveAsync(ApplicationUser user)
    {
        ArgumentNullException.ThrowIfNull(user);

        return ResolveAsync(GetPolicyUserType(user.UserType, user.IsAdministrator), user.StoreId);
    }

    public virtual async Task<InactivityPolicy> ResolveAsync(string userType, string storeId)
    {
        var policyName = policySettings.GetPolicyName(userType);
        var (values, inheritsDefaultPolicy) = await GetGlobalPolicyValuesAsync(policyName);

        var policy = AbstractTypeFactory<InactivityPolicy>.TryCreateInstance();
        policy.UserType = userType;
        policy.Source = inheritsDefaultPolicy || policyName == Inactivity.DefaultPolicyName ? InactivityPolicySource.Default : InactivityPolicySource.UserType;

        if (!string.IsNullOrEmpty(storeId))
        {
            var storeValues = await GetStorePolicyValuesAsync(policyName, inheritsDefaultPolicy, storeId);

            if (!storeValues.InheritsMode)
            {
                policy.Source = InactivityPolicySource.Store;
                policy.StoreId = storeId;
                values = storeValues.FillFrom(values);
            }
        }

        ApplyValues(policy, values);

        return policy;
    }

    public static string GetPolicyUserType(string userType, bool isAdministrator)
    {
        if (isAdministrator)
        {
            return nameof(UserType.Administrator);
        }

        return string.IsNullOrEmpty(userType) ? nameof(UserType.Customer) : userType;
    }

    protected virtual void ApplyValues(InactivityPolicy policy, PolicyValues values)
    {
        if (!Enum.TryParse<InactivityLockoutMode>(values.Mode?.ToString(), ignoreCase: true, out var mode))
        {
            policy.ValidationError = $"Unknown mode '{values.Mode}'";
            return;
        }

        policy.Mode = mode;

        if (!TryConvertToInt(values.DaysUntilLock, out var days))
        {
            policy.ValidationError = $"Days until lock '{values.DaysUntilLock}' is not a number";
            return;
        }

        policy.DaysUntilLock = days;

        if (!InactivityPolicy.TryParseWarningDays(values.WarningDays?.ToString(), out var warningDays))
        {
            policy.ValidationError = $"Warning days '{values.WarningDays}' is not a list of numbers";
            return;
        }

        policy.WarningDays = warningDays;
        policy.Validate();
    }

    protected virtual async Task<(PolicyValues Values, bool InheritsDefaultPolicy)> GetGlobalPolicyValuesAsync(string policyName)
    {
        var values = await GetGlobalValuesAsync(policyName);

        if (policyName != Inactivity.DefaultPolicyName && values.InheritsMode)
        {
            return (await GetGlobalValuesAsync(Inactivity.DefaultPolicyName), true);
        }

        if (values.HasEmptyValue)
        {
            values = values.FillFrom(await GetGlobalValuesAsync(Inactivity.DefaultPolicyName));
        }

        return (values, false);
    }

    protected virtual async Task<PolicyValues> GetStorePolicyValuesAsync(string policyName, bool inheritsDefaultPolicy, string storeId)
    {
        var values = await GetStoreValuesAsync(policyName, storeId);

        return values.InheritsMode && inheritsDefaultPolicy
            ? await GetStoreValuesAsync(Inactivity.DefaultPolicyName, storeId)
            : values;
    }

    protected virtual Task<PolicyValues> GetGlobalValuesAsync(string policyName)
    {
        return GetValuesAsync(Inactivity.ModeName(policyName), Inactivity.DaysUntilLockName(policyName), Inactivity.WarningDaysName(policyName));
    }

    protected virtual Task<PolicyValues> GetStoreValuesAsync(string policyName, string storeId)
    {
        return GetValuesAsync(Inactivity.StoreModeName(policyName), Inactivity.StoreDaysUntilLockName(policyName), Inactivity.StoreWarningDaysName(policyName), nameof(Store), storeId);
    }

    protected virtual async Task<PolicyValues> GetValuesAsync(string modeName, string daysUntilLockName, string warningDaysName, string objectType = null, string objectId = null)
    {
        var values = (await settingsManager.GetObjectSettingsAsync([modeName, daysUntilLockName, warningDaysName], objectType, objectId))
            .ToDictionary(x => x.Name, x => x.Value ?? x.DefaultValue, StringComparer.OrdinalIgnoreCase);

        return new PolicyValues(
            values.GetValueOrDefault(modeName),
            values.GetValueOrDefault(daysUntilLockName),
            values.GetValueOrDefault(warningDaysName));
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

    protected sealed record PolicyValues(object Mode, object DaysUntilLock, object WarningDays)
    {
        public bool InheritsMode => IsEmpty(Mode) || Mode.ToString().EqualsIgnoreCase(InactivityPolicySettings.InheritMode);

        public bool HasEmptyValue => IsEmpty(DaysUntilLock) || IsEmpty(WarningDays);

        public PolicyValues FillFrom(PolicyValues fallback)
        {
            return new PolicyValues(
                Mode,
                IsEmpty(DaysUntilLock) ? fallback.DaysUntilLock : DaysUntilLock,
                IsEmpty(WarningDays) ? fallback.WarningDays : WarningDays);
        }
    }
}
