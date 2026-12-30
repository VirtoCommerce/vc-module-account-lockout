using System;
using System.Collections.Generic;
using System.Linq;
using VirtoCommerce.AccountLockout.Core.Models;
using VirtoCommerce.AccountLockout.Core.Services;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Settings;
using static VirtoCommerce.AccountLockout.Core.ModuleConstants.Settings;

namespace VirtoCommerce.AccountLockout.Data.Services;

public class InactivityPolicySettings : IInactivityPolicySettings
{
    public const string InheritMode = "Inherit";

    private HashSet<string> _userTypes = new(StringComparer.OrdinalIgnoreCase);
    private List<SettingDescriptor> _globalSettings = [];
    private List<SettingDescriptor> _storeSettings = [];

    public IReadOnlyCollection<SettingDescriptor> GlobalSettings => _globalSettings;

    public IReadOnlyCollection<SettingDescriptor> StoreSettings => _storeSettings;

    public string GetPolicyName(string userType)
    {
        return !string.IsNullOrEmpty(userType) && _userTypes.TryGetValue(userType, out var registeredUserType)
            ? registeredUserType
            : Inactivity.DefaultPolicyName;
    }

    public void Initialize(IEnumerable<string> userTypes)
    {
        ArgumentNullException.ThrowIfNull(userTypes);

        var types = userTypes
            .Where(x => !string.IsNullOrWhiteSpace(x) && !x.EqualsIgnoreCase(Inactivity.DefaultPolicyName))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var globalSettings = new List<SettingDescriptor>();
        var storeSettings = new List<SettingDescriptor>();

        foreach (var userType in types.Append(Inactivity.DefaultPolicyName))
        {
            globalSettings.AddRange(CreateGlobalSettings(userType));
            storeSettings.AddRange(CreateStoreSettings(userType));
        }

        _userTypes = new HashSet<string>(types, StringComparer.OrdinalIgnoreCase);
        _globalSettings = globalSettings;
        _storeSettings = storeSettings;
    }

    protected virtual bool InheritsDefaultPolicy(string userType)
    {
        return !userType.EqualsIgnoreCase(Inactivity.DefaultPolicyName)
            && !Enum.GetNames<UserType>().Contains(userType, StringComparer.OrdinalIgnoreCase);
    }

    protected virtual int GetDefaultDaysUntilLock(string userType)
    {
        return userType.EqualsIgnoreCase(nameof(UserType.Administrator)) || userType.EqualsIgnoreCase(nameof(UserType.Manager))
            ? Inactivity.StaffDaysUntilLock
            : Inactivity.DefaultDaysUntilLock;
    }

    protected virtual IEnumerable<SettingDescriptor> CreateGlobalSettings(string userType)
    {
        var groupName = GetGroupName(userType);
        var title = GetTitle(userType);

        var inherits = InheritsDefaultPolicy(userType);
        var modes = Enum.GetNames<InactivityLockoutMode>();

        yield return new SettingDescriptor
        {
            Name = Inactivity.ModeName(userType),
            DisplayName = $"{title}: mode",
            GroupName = groupName,
            ValueType = SettingValueType.ShortText,
            AllowedValues = (inherits ? modes.Prepend(InheritMode) : modes).ToArray<object>(),
            DefaultValue = inherits ? InheritMode : nameof(InactivityLockoutMode.Lock),
        };

        yield return new SettingDescriptor
        {
            Name = Inactivity.DaysUntilLockName(userType),
            DisplayName = $"{title}: days without sign-in until lock",
            GroupName = groupName,
            ValueType = SettingValueType.PositiveInteger,
            DefaultValue = inherits ? null : GetDefaultDaysUntilLock(userType),
        };

        yield return new SettingDescriptor
        {
            Name = Inactivity.WarningDaysName(userType),
            DisplayName = $"{title}: warning days before lock, comma-separated, or \"none\"",
            GroupName = groupName,
            ValueType = SettingValueType.ShortText,
            DefaultValue = inherits ? null : Inactivity.DefaultWarningDays,
        };
    }

    protected virtual IEnumerable<SettingDescriptor> CreateStoreSettings(string userType)
    {
        var groupName = GetGroupName(userType);
        var title = GetTitle(userType);

        yield return new SettingDescriptor
        {
            Name = Inactivity.StoreModeName(userType),
            DisplayName = $"{title}: mode in this store",
            GroupName = groupName,
            ValueType = SettingValueType.ShortText,
            AllowedValues = new[] { InheritMode }.Concat(Enum.GetNames<InactivityLockoutMode>()).ToArray<object>(),
            DefaultValue = InheritMode,
        };

        yield return new SettingDescriptor
        {
            Name = Inactivity.StoreDaysUntilLockName(userType),
            DisplayName = $"{title}: days without sign-in until lock in this store; applies when the mode in this store is not Inherit, empty: the global value",
            GroupName = groupName,
            ValueType = SettingValueType.PositiveInteger,
        };

        yield return new SettingDescriptor
        {
            Name = Inactivity.StoreWarningDaysName(userType),
            DisplayName = $"{title}: warning days before lock in this store, comma-separated, or \"none\"; applies when the mode in this store is not Inherit, empty: the global value",
            GroupName = groupName,
            ValueType = SettingValueType.ShortText,
        };
    }

    protected virtual string GetGroupName(string userType)
    {
        return $"{Inactivity.GroupName}|{GetTitle(userType)}";
    }

    protected virtual string GetTitle(string userType)
    {
        return userType == Inactivity.DefaultPolicyName ? "Other user types" : userType;
    }
}
