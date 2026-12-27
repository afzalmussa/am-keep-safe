using AMKeepSafe.Core.Browsers;
using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Checks.Rules;
using AMKeepSafe.Core.Platform;
using AMKeepSafe.Tests.Support;

namespace AMKeepSafe.Tests.Checks.Rules;

public class UacCheckTests
{
    [Theory]
    [InlineData(1, 5, UacCheck.On)]
    [InlineData(1, 2, UacCheck.On)]
    [InlineData(null, null, UacCheck.On)]   // Windows' defaults when nothing is set
    [InlineData(1, 0, UacCheck.NeverNotify)]
    [InlineData(0, 5, UacCheck.Off)]
    [InlineData(0, 0, UacCheck.Off)]
    public void Reads_the_two_settings(int? enableLua, int? consent, string expected)
    {
        Assert.Equal(expected, UacCheck.Evaluate(enableLua, consent).Code);
    }

    [Fact]
    public async Task Reads_the_real_registry_location()
    {
        var registry = new FakeRegistry()
            .Set(RegistryRoot.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", 0);

        var outcome = await new UacCheck(registry).RunAsync(CheckCatalog.LoadEmbedded()[UacCheck.CheckId], CancellationToken.None);

        Assert.Equal(UacCheck.Off, outcome.Code);
    }
}

public class RemoteDesktopCheckTests
{
    [Theory]
    [InlineData(0, false, RemoteDesktopCheck.On)]
    [InlineData(1, false, RemoteDesktopCheck.Off)]
    [InlineData(null, false, RemoteDesktopCheck.Off)]
    [InlineData(0, true, RemoteDesktopCheck.Off)]  // Home editions can't accept connections
    public void Rules(int? deny, bool home, string expected)
    {
        Assert.Equal(expected, RemoteDesktopCheck.Evaluate(deny, home).Code);
    }

    [Theory]
    [InlineData("Core", true)]
    [InlineData("CoreSingleLanguage", true)]
    [InlineData("Professional", false)]
    [InlineData("Enterprise", false)]
    public void Knows_a_Home_edition_by_its_edition_id(string edition, bool home)
    {
        Assert.Equal(home, new WindowsVersionFacts("Windows 10 Home", edition, null, 26200).IsHomeEdition);
    }

    [Fact]
    public async Task Remote_Desktop_on_a_Pro_PC_is_flagged()
    {
        var registry = HealthyPc.Registry()
            .Set(RegistryRoot.LocalMachine, WindowsVersionFacts.CurrentVersionKey, "EditionID", "Professional")
            .Set(RegistryRoot.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Terminal Server", "fDenyTSConnections", 0);

        var outcome = await new RemoteDesktopCheck(registry).RunAsync(CheckCatalog.LoadEmbedded()[RemoteDesktopCheck.CheckId], CancellationToken.None);

        Assert.Equal(RemoteDesktopCheck.On, outcome.Code);
    }
}

public class BackupCheckTests
{
    private const string Accounts = @"Software\Microsoft\OneDrive\Accounts";
    private const string ShellFolders = @"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders";
    private const string RestoreClients = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SPP\Clients";
    private const string RestoreClient = "{09F7EDC5-294E-4180-AF6A-FB0E6A0E9513}";

    private static readonly BackupCheck.Settings Settings =
        CheckCatalog.LoadEmbedded()[BackupCheck.CheckId].ParametersAs<BackupCheck.Settings>();

    [Fact]
    public void Sees_which_main_folders_OneDrive_is_backing_up()
    {
        var registry = new FakeRegistry()
            .Set(RegistryRoot.CurrentUser, $@"{Accounts}\Personal", "UserFolder", @"C:\Users\Pat\OneDrive")
            .Set(RegistryRoot.CurrentUser, ShellFolders, "Desktop", @"C:\Users\Pat\OneDrive\Desktop")
            .Set(RegistryRoot.CurrentUser, ShellFolders, "Personal", @"C:\Users\Pat\OneDrive\Documents")
            .Set(RegistryRoot.CurrentUser, ShellFolders, "My Pictures", @"C:\Users\Pat\Pictures");

        Assert.Equal(["Desktop", "Documents"], BackupCheck.Read(registry).OneDriveFolders);
    }

    [Fact]
    public void A_folder_whose_name_merely_starts_like_OneDrive_doesnt_count()
    {
        var registry = new FakeRegistry()
            .Set(RegistryRoot.CurrentUser, $@"{Accounts}\Personal", "UserFolder", @"C:\Users\Pat\OneDrive")
            .Set(RegistryRoot.CurrentUser, ShellFolders, "Personal", @"C:\Users\Pat\OneDriveOld\Documents");

        Assert.Empty(BackupCheck.Read(registry).OneDriveFolders);
    }

    [Fact]
    public void Works_with_a_work_OneDrive_account_too()
    {
        var registry = new FakeRegistry()
            .Set(RegistryRoot.CurrentUser, $@"{Accounts}\Business1", "UserFolder", @"C:\Users\Pat\OneDrive - Pat Ltd")
            .Set(RegistryRoot.CurrentUser, ShellFolders, "Desktop", @"C:\Users\Pat\OneDrive - Pat Ltd\Desktop");

        Assert.Equal(["Desktop"], BackupCheck.Read(registry).OneDriveFolders);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Reads_whether_System_Restore_is_on(bool listed, bool disabledByPolicy)
    {
        var registry = new FakeRegistry();
        if (listed)
        {
            registry.Set(RegistryRoot.LocalMachine, RestoreClients, RestoreClient, new[] { @"\\?\Volume{abc}\:" });
        }

        if (disabledByPolicy)
        {
            registry.Set(RegistryRoot.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore", "DisableSR", 1)
                .Set(RegistryRoot.LocalMachine, RestoreClients, RestoreClient, new[] { @"\\?\Volume{abc}\:" });
        }

        Assert.Equal(listed && !disabledByPolicy, BackupCheck.Read(registry).SystemRestoreOn);
    }

    [Fact]
    public void Sees_File_History()
    {
        var registry = new FakeRegistry()
            .Set(RegistryRoot.LocalMachine, @"SYSTEM\CurrentControlSet\Services\fhsvc\Parameters\Configs", @"C:\Users\Pat\AppData\Local\Microsoft\Windows\FileHistory\Configuration\Config", 1);

        Assert.True(BackupCheck.Read(registry).FileHistoryOn);
    }

    [Theory]
    [InlineData(true, true, BackupCheck.AllOn)]
    [InlineData(true, false, BackupCheck.RestoreOff)]
    [InlineData(false, true, BackupCheck.NoFileBackup)]
    [InlineData(false, false, BackupCheck.NothingOn)]
    public void Rules(bool filesBackedUp, bool restoreOn, string expected)
    {
        var facts = new BackupFacts(false, filesBackedUp ? ["Documents"] : [], restoreOn);

        Assert.Equal(expected, BackupCheck.Evaluate(facts, Settings).Code);
    }

    [Fact]
    public void Unknown_System_Restore_isnt_held_against_the_PC()
    {
        Assert.Equal(BackupCheck.AllOn, BackupCheck.Evaluate(new BackupFacts(true, [], null), Settings).Code);
    }

    [Fact]
    public void Says_how_files_are_backed_up_in_everyday_words()
    {
        var outcome = BackupCheck.Evaluate(new BackupFacts(true, ["Desktop", "Documents"], true), Settings);

        Assert.Equal("OneDrive is backing up your Desktop and Documents folders. File History is backing up your files.", outcome.Values["backupHow"]);
    }

    private static readonly PcContext SameAccount = new(false, @"PC\Pat", @"PC\Pat");
    private static readonly PcContext OtherAccount = new(false, @"PC\Admin", @"PC\Pat");

    [Fact]
    public void On_the_persons_own_account_OneDrive_counts_and_there_is_no_note()
    {
        var outcome = BackupCheck.Evaluate(new BackupFacts(false, ["Documents"], true), Settings, SameAccount);

        Assert.Equal(BackupCheck.AllOn, outcome.Code);
        Assert.Equal("", outcome.Values["accountNote"]);
    }

    [Fact]
    public void Another_accounts_OneDrive_isnt_counted_as_the_persons_backup()
    {
        var outcome = BackupCheck.Evaluate(new BackupFacts(false, ["Desktop", "Documents"], true), Settings, OtherAccount);

        Assert.Equal(BackupCheck.OneDriveNotChecked, outcome.Code);
        Assert.DoesNotContain("OneDrive is backing up", outcome.Values["backupHow"]);
        Assert.Contains(@"running as PC\Admin", outcome.Values["accountNote"]);
        Assert.Contains(@"not for PC\Pat", outcome.Values["accountNote"]);
        Assert.Contains("OneDrive wasn't counted", outcome.Detail);
    }

    [Theory]
    [InlineData(true, BackupCheck.OneDriveNotChecked)]
    [InlineData(false, BackupCheck.OneDriveNotCheckedRestoreOff)]
    public void Without_File_History_it_doesnt_say_the_persons_files_arent_backed_up(bool restoreOn, string expected)
    {
        var catalog = CheckCatalog.LoadEmbedded();
        var outcome = BackupCheck.Evaluate(new BackupFacts(false, ["Documents"], restoreOn), Settings, OtherAccount);

        var shown = catalog.Render(catalog[BackupCheck.CheckId], outcome);

        Assert.Equal(expected, outcome.Code);
        Assert.Equal(restoreOn ? CheckStatus.Info : CheckStatus.Attention, shown.Status);
        Assert.Contains(@"can't tell whether PC\Pat's files are backed up", shown.Summary);
        Assert.DoesNotContain("We couldn't see File History or OneDrive", shown.Summary);
        Assert.Contains(shown.HowToFix, step => step.Contains(@"open OneDrive while PC\Pat is signed in", StringComparison.Ordinal));
    }

    [Fact]
    public void File_History_still_counts_on_another_account_because_it_covers_the_PC()
    {
        var outcome = BackupCheck.Evaluate(new BackupFacts(true, ["Documents"], true), Settings, OtherAccount);

        Assert.Equal(BackupCheck.AllOn, outcome.Code);
        Assert.Equal("File History is backing up your files.", outcome.Values["backupHow"]);
        Assert.StartsWith(" AM Keep Safe is running as", outcome.Values["accountNote"]);
    }

    [Fact]
    public void The_note_reads_as_part_of_the_shown_summary()
    {
        var catalog = CheckCatalog.LoadEmbedded();
        var outcome = BackupCheck.Evaluate(new BackupFacts(true, ["Documents"], true), Settings, OtherAccount);

        var summary = catalog.Render(catalog[BackupCheck.CheckId], outcome).Summary;

        Assert.EndsWith(@"open OneDrive while PC\Pat is signed in.", summary);
        Assert.Contains("causes trouble. AM Keep Safe is running as", summary);
    }

    [Fact]
    public async Task Asks_which_account_it_is_running_as()
    {
        var registry = new FakeRegistry()
            .Set(RegistryRoot.CurrentUser, $@"{Accounts}\Personal", "UserFolder", @"C:\Users\Admin\OneDrive")
            .Set(RegistryRoot.CurrentUser, ShellFolders, "Personal", @"C:\Users\Admin\OneDrive\Documents");
        var definition = CheckCatalog.LoadEmbedded()[BackupCheck.CheckId];

        var own = await new BackupCheck(registry, new FakePcContext(SameAccount)).RunAsync(definition, CancellationToken.None);
        var other = await new BackupCheck(registry, new FakePcContext(OtherAccount)).RunAsync(definition, CancellationToken.None);

        Assert.Equal(BackupCheck.OneDriveNotCheckedRestoreOff, other.Code);
        Assert.Equal(BackupCheck.RestoreOff, own.Code);
    }

    [Fact]
    public async Task If_the_account_cant_be_told_it_is_treated_as_the_persons_own()
    {
        var registry = new FakeRegistry()
            .Set(RegistryRoot.CurrentUser, $@"{Accounts}\Personal", "UserFolder", @"C:\Users\Pat\OneDrive")
            .Set(RegistryRoot.CurrentUser, ShellFolders, "Personal", @"C:\Users\Pat\OneDrive\Documents");

        var outcome = await new BackupCheck(registry, new FailingPcContext())
            .RunAsync(CheckCatalog.LoadEmbedded()[BackupCheck.CheckId], CancellationToken.None);

        Assert.Equal("", outcome.Values["accountNote"]);
        Assert.Contains("OneDrive is backing up", outcome.Values["backupHow"]);
    }

    private sealed class FailingPcContext : IPcContextInfo
    {
        public Task<PcContext> GetAsync(CancellationToken cancellationToken) => throw new InvalidOperationException("PowerShell failed");
    }
}

public class RememberedPcContextTests
{
    private sealed class CountingPcContext(bool failFirst = false) : IPcContextInfo
    {
        public int Calls { get; private set; }

        public Task<PcContext> GetAsync(CancellationToken cancellationToken)
        {
            Calls++;
            if (failFirst && Calls == 1)
            {
                throw new InvalidOperationException("PowerShell failed");
            }

            return Task.FromResult(new PcContext(false, @"PC\Admin", @"PC\Pat"));
        }
    }

    [Fact]
    public async Task Asks_Windows_once_and_remembers()
    {
        var inner = new CountingPcContext();
        var remembered = new RememberedPcContext(inner);

        var first = await remembered.GetAsync(CancellationToken.None);
        var second = await remembered.GetAsync(CancellationToken.None);

        Assert.Equal(1, inner.Calls);
        Assert.Same(first, second);
    }

    [Fact]
    public async Task A_failed_attempt_isnt_remembered()
    {
        var inner = new CountingPcContext(failFirst: true);
        var remembered = new RememberedPcContext(inner);

        await Assert.ThrowsAsync<InvalidOperationException>(() => remembered.GetAsync(CancellationToken.None));
        var context = await remembered.GetAsync(CancellationToken.None);

        Assert.True(context.IsDifferentAccount);
        Assert.Equal(2, inner.Calls);
    }
}
