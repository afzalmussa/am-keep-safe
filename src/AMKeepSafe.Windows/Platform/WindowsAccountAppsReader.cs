using System.Security;
using System.Security.Principal;
using AMKeepSafe.Core.Platform;
using Microsoft.Win32;

namespace AMKeepSafe.Windows.Platform;

/// <summary>
/// Reads another account's list of installed apps from its own registry settings, which Windows keeps
/// loaded under HKEY_USERS while that account is signed in. Reads only.
/// </summary>
public sealed class WindowsAccountAppsReader : IAccountAppsReader
{
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";

    public IReadOnlyList<string>? InstalledProgramNames(string account)
    {
        try
        {
            var sid = new NTAccount(account).Translate(typeof(SecurityIdentifier)).Value;

            // Not loaded means the account isn't signed in, so its list can't be read.
            using var settings = Registry.Users.OpenSubKey(sid);
            if (settings is null)
            {
                return null;
            }

            using var uninstall = settings.OpenSubKey(UninstallKey);
            if (uninstall is null)
            {
                return [];
            }

            var names = new List<string>();
            foreach (var sub in uninstall.GetSubKeyNames())
            {
                using var key = uninstall.OpenSubKey(sub);
                if (key?.GetValue("DisplayName") is string { Length: > 0 } name && !string.IsNullOrWhiteSpace(name))
                {
                    names.Add(name.Trim());
                }
            }

            return names;
        }
        catch (SystemException)
        {
            // An unknown account, no permission or a registry error all mean the list couldn't be read.
            return null;
        }
    }
}
