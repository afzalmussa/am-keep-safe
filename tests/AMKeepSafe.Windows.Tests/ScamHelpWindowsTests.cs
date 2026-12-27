using AMKeepSafe.Core.Checks.Rules;
using AMKeepSafe.Core.Fixes;
using AMKeepSafe.Core.Platform;
using AMKeepSafe.Core.ScamHelp;
using AMKeepSafe.Windows.Checks;
using AMKeepSafe.Windows.Fixes;
using AMKeepSafe.Windows.Platform;

namespace AMKeepSafe.Windows.Tests;

/// <summary>Reads this PC's list of installed apps the way the Scam help tab does. Nothing is removed.</summary>
public class ScamHelpWindowsTests
{
    [Fact]
    public void Uninstallers_may_only_run_from_this_PCs_Program_Files()
    {
        var folders = WindowsSystemChanger.TrustedFolders;

        Assert.True(Directory.Exists(folders.ProgramFiles));
        Assert.True(Directory.Exists(folders.System));
        Assert.True(File.Exists(Path.Combine(folders.System, "msiexec.exe")));
    }

    [Fact]
    public void Finds_remote_control_apps_on_this_PC_and_only_offers_safe_uninstallers()
    {
        var finder = new RemoteToolFinder(RemoteToolList.LoadEmbedded(), new WindowsRegistryReader(), new WindowsProcessList(), WindowsSystemChanger.TrustedFolders);

        var found = finder.Find();

        foreach (var install in found.SelectMany(t => t.Installs).Where(i => i.CanRemove))
        {
            Assert.Equal(RegistryRoot.LocalMachine, install.Root);
            Assert.True(
                install.Command!.FileName.StartsWith(WindowsSystemChanger.TrustedFolders.ProgramFiles, StringComparison.OrdinalIgnoreCase)
                || install.Command.FileName.StartsWith(WindowsSystemChanger.TrustedFolders.ProgramFilesX86, StringComparison.OrdinalIgnoreCase)
                || install.Command.FileName.EndsWith(@"\msiexec.exe", StringComparison.OrdinalIgnoreCase),
                install.Command.ToString());
        }
    }

    [Fact]
    public async Task An_app_whose_entry_has_gone_reads_as_removed()
    {
        var changer = new WindowsSystemChanger(new PowerShellRunner(new ListLog()), new WindowsRegistryReader());
        var change = new SettingChange
        {
            Key = "remove", Kind = ChangeKind.Uninstall, Root = RegistryRoot.LocalMachine,
            RegistryKey = $@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\AMKeepSafe.Tests.{Guid.NewGuid():N}", Target = "Nothing",
        };

        Assert.Equal(SettingChange.Removed, await changer.ReadAsync(change, CancellationToken.None));
    }
}
