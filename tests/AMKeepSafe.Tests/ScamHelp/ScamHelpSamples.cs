using AMKeepSafe.Core.Browsers;
using AMKeepSafe.Core.Checks.Rules;
using AMKeepSafe.Core.Platform;
using AMKeepSafe.Core.ScamHelp;
using AMKeepSafe.Tests.Support;

namespace AMKeepSafe.Tests.ScamHelp;

/// <summary>Remote control apps as Windows lists them, for the Scam help tests.</summary>
public static class ScamHelpSamples
{
    public const string Uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    public const string Uninstall32 = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";

    public static readonly TrustedFolders Folders = new(@"C:\Program Files", @"C:\Program Files (x86)", @"C:\Windows\system32");

    public static readonly RemoteToolList Tools = RemoteToolList.LoadEmbedded();

    public static readonly InstalledRemoteApp RemovableAnyDesk = new(
        "AnyDesk",
        RegistryRoot.LocalMachine,
        $@"{Uninstall32}\AnyDesk",
        new UninstallCommand(@"C:\Program Files (x86)\AnyDesk\AnyDesk.exe", "--uninstall"));

    /// <summary>Adds an entry to Windows' list of installed apps.</summary>
    public static FakeRegistry Installed(this FakeRegistry registry, RegistryRoot root, string id, string name, string? uninstall, bool use32 = false)
    {
        registry.Set(root, $@"{Uninstall}\{id}", "DisplayName", name, use32);
        if (uninstall is not null)
        {
            registry.Set(root, $@"{Uninstall}\{id}", "UninstallString", uninstall, use32);
        }

        return registry;
    }

    public static RemoteToolFinder Finder(FakeRegistry registry, params string[] running) =>
        new(Tools, registry, new FakeProcesses(running), Folders);

    /// <summary>Another account approved the prompt; the signed-in person's own list holds these.</summary>
    public static RemoteToolFinder FinderOnAnotherAccount(FakeRegistry registry, FakeAccountApps theirs) =>
        new(Tools, registry, new FakeProcesses(), Folders,
            new SignedInPersonAppsReader(new FakePcContext(new PcContext(false, @"PC\Admin", @"PC\Pat")), theirs));
}
