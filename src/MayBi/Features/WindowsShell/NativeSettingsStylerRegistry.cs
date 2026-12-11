using System;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;

namespace MayBi;

// The adapter inside Windows Settings reads its single "Theme" value from this key.
internal static class NativeSettingsStylerRegistry
{
    internal const string SettingsKey = @"Software\MayBi\WindowsIntegration\SettingsStyler";
    private const string ThemeValue = "Theme";
    // ALL APPLICATION PACKAGES and ALL RESTRICTED APPLICATION PACKAGES.
    private static readonly string[] PackagedApplicationGroups = ["S-1-15-2-1", "S-1-15-2-2"];

    // Writes the author's theme identifier for a stored theme title. An empty title means no style.
    internal static void WriteTheme(string? title)
    {
        string id = string.IsNullOrEmpty(title) ? "" : NativeSettingsStylerThemes.IdOf(title);
        using (var values = Registry.CurrentUser.CreateSubKey(SettingsKey))
            values.SetValue(ThemeValue, id, RegistryValueKind.String);
        GrantPackagedApplicationRead();
    }

    // Applies only to a key that already exists, so disabling the feature never creates settings.
    internal static void ClearTheme()
    {
        using var values = Registry.CurrentUser.OpenSubKey(SettingsKey, writable: true);
        values?.SetValue(ThemeValue, "", RegistryValueKind.String);
    }

    // The packaged Settings app can read HKCU values only when the key grants its package groups read access.
    private static void GrantPackagedApplicationRead()
    {
        const RegistryRights rights = RegistryRights.ReadKey;
        const InheritanceFlags inheritance = InheritanceFlags.ContainerInherit;
        using var key = Registry.CurrentUser.OpenSubKey(SettingsKey, RegistryKeyPermissionCheck.ReadWriteSubTree,
            RegistryRights.ReadPermissions | RegistryRights.ChangePermissions);
        if (key == null) return;
        RegistrySecurity security = key.GetAccessControl(AccessControlSections.Access);
        bool changed = false;
        foreach (string sid in PackagedApplicationGroups)
        {
            bool present = security.GetAccessRules(true, true, typeof(SecurityIdentifier))
                .OfType<RegistryAccessRule>()
                .Any(rule => rule.IdentityReference.Value == sid && rule.AccessControlType == AccessControlType.Allow &&
                    (rule.RegistryRights & rights) == rights && (rule.InheritanceFlags & inheritance) == inheritance);
            if (present) continue;
            security.AddAccessRule(new RegistryAccessRule(new SecurityIdentifier(sid), rights, inheritance,
                PropagationFlags.None, AccessControlType.Allow));
            changed = true;
        }
        if (changed) key.SetAccessControl(security);
    }
}
