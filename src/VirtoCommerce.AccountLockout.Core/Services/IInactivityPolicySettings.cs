using System.Collections.Generic;
using VirtoCommerce.Platform.Core.Settings;

namespace VirtoCommerce.AccountLockout.Core.Services;

public interface IInactivityPolicySettings
{
    bool HasUserType(string userType);

    IReadOnlyCollection<SettingDescriptor> GlobalSettings { get; }

    IReadOnlyCollection<SettingDescriptor> StoreSettings { get; }

    void Initialize(IEnumerable<string> userTypes);
}
