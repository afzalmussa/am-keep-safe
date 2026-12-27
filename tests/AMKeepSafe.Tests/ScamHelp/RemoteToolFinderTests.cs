using AMKeepSafe.Core.Fixes;
using AMKeepSafe.Core.Logging;
using AMKeepSafe.Core.Platform;
using AMKeepSafe.Core.ScamHelp;
using AMKeepSafe.Tests.Support;

namespace AMKeepSafe.Tests.ScamHelp;

public class RemoteToolFinderTests
{
    internal const string AnyDeskUninstall = @"""C:\Program Files (x86)\AnyDesk\AnyDesk.exe"" --uninstall";

    [Fact]
    public void Finds_nothing_on_a_PC_without_remote_control_apps()
    {
        var registry = new FakeRegistry().Installed(RegistryRoot.LocalMachine, "Notepad++", "Notepad++ (64-bit x64)", @"""C:\Program Files\Notepad++\uninstall.exe""");

        Assert.Empty(ScamHelpSamples.Finder(registry, "notepad++").Find());
    }

    [Fact]
    public void An_app_installed_for_everyone_can_be_removed_with_its_own_uninstaller()
    {
        var registry = new FakeRegistry().Installed(RegistryRoot.LocalMachine, "AnyDesk", "AnyDesk", AnyDeskUninstall, use32: true);

        var tool = Assert.Single(ScamHelpSamples.Finder(registry).Find());

        Assert.Equal("AnyDesk", tool.Name);
        Assert.True(tool.Installed);
        Assert.False(tool.Open);
        var install = Assert.Single(tool.Installs);
        Assert.True(install.CanRemove);
        Assert.Equal(RegistryRoot.LocalMachine, install.Root);
        Assert.Equal($@"{ScamHelpSamples.Uninstall32}\AnyDesk", install.KeyPath);
        Assert.Equal(@"C:\Program Files (x86)\AnyDesk\AnyDesk.exe", install.Command!.FileName);
    }

    [Fact]
    public void An_app_listed_for_one_Windows_account_is_never_run_with_administrator_permission()
    {
        var registry = new FakeRegistry().Installed(RegistryRoot.CurrentUser, "TeamViewer", "TeamViewer", @"""C:\Program Files\TeamViewer\uninstall.exe""");

        var install = Assert.Single(Assert.Single(ScamHelpSamples.Finder(registry).Find()).Installs);

        Assert.Equal(RegistryRoot.CurrentUser, install.Root);
        Assert.False(install.CanRemove);
    }

    [Fact]
    public void An_app_whose_uninstaller_the_app_will_not_run_points_to_Installed_apps()
    {
        var registry = new FakeRegistry().Installed(RegistryRoot.LocalMachine, "RustDesk", "RustDesk", @"C:\Users\Pat\AppData\Local\rustdesk\uninstall.exe");

        var install = Assert.Single(Assert.Single(ScamHelpSamples.Finder(registry).Find()).Installs);

        Assert.Null(install.Command);
        Assert.False(install.CanRemove);
    }

    [Fact]
    public void An_app_open_right_now_but_not_installed_is_found_with_nothing_to_remove()
    {
        var tool = Assert.Single(ScamHelpSamples.Finder(new FakeRegistry(), "AnyDesk.exe").Find());

        Assert.True(tool.Open);
        Assert.False(tool.Installed);
        Assert.Empty(tool.Installs);
    }

    [Fact]
    public void Quick_Assist_is_part_of_Windows_so_it_is_only_found_when_open()
    {
        var registry = new FakeRegistry().Installed(RegistryRoot.LocalMachine, "QuickAssist", "Quick Assist", @"""C:\Program Files\QuickAssist\uninstall.exe""");

        Assert.Empty(ScamHelpSamples.Finder(registry).Find());
    }

    [Fact]
    public void Names_that_only_look_similar_are_left_out()
    {
        var registry = new FakeRegistry().Installed(RegistryRoot.LocalMachine, "Hamachi", "LogMeIn Hamachi", @"""C:\Program Files (x86)\LogMeIn Hamachi\uninstall.exe""");

        Assert.Empty(ScamHelpSamples.Finder(registry).Find());
    }

    [Fact]
    public void The_same_app_listed_twice_is_shown_once_preferring_the_entry_for_everyone()
    {
        var registry = new FakeRegistry()
            .Installed(RegistryRoot.CurrentUser, "AnyDesk", "AnyDesk", AnyDeskUninstall)
            .Installed(RegistryRoot.LocalMachine, "AnyDesk", "AnyDesk", AnyDeskUninstall, use32: true);

        var install = Assert.Single(Assert.Single(ScamHelpSamples.Finder(registry).Find()).Installs);

        Assert.Equal(RegistryRoot.LocalMachine, install.Root);
    }

    [Fact]
    public void Entries_without_a_name_are_skipped()
    {
        var registry = new FakeRegistry().Set(RegistryRoot.LocalMachine, $@"{ScamHelpSamples.Uninstall}\AnyDesk", "UninstallString", AnyDeskUninstall);

        Assert.Empty(ScamHelpSamples.Finder(registry).Find());
    }

    [Fact]
    public void Agrees_with_the_Safety_check_on_what_counts_as_installed()
    {
        foreach (var tool in ScamHelpSamples.Tools.Tools.Where(t => !t.OnlyWhenOpen))
        {
            var name = tool.InstalledNames[0];
            var registry = new FakeRegistry().Installed(RegistryRoot.LocalMachine, "X", name, null);
            var found = ScamHelpSamples.Finder(registry).Find();
            var check = ScamHelpSamples.Tools.Find([name], []);

            Assert.Equal(check.Select(t => t.Name), found.Select(t => t.Name));
        }
    }
}

public class RemoveRemoteToolFixTests
{
    private static readonly FixCatalog Catalog = FixCatalog.LoadEmbedded();

    [Fact]
    public async Task Plans_one_change_that_runs_the_uninstaller_and_cannot_be_undone()
    {
        var text = Catalog[RemoveRemoteToolFix.FixId];

        var change = Assert.Single(await new RemoveRemoteToolFix(ScamHelpSamples.RemovableAnyDesk).PlanAsync(text, CancellationToken.None));

        Assert.Equal(ChangeKind.Uninstall, change.Kind);
        Assert.Equal(RegistryRoot.LocalMachine, change.Root);
        Assert.Equal(ScamHelpSamples.RemovableAnyDesk.KeyPath, change.RegistryKey);
        Assert.Equal(SettingChange.Installed, change.From);
        Assert.Equal(SettingChange.Removed, change.To);
        Assert.Equal(UndoSupport.CantUndo, change.Undo);
        Assert.False(change.IsRemoval);
        Assert.Equal([@"""C:\Program Files (x86)\AnyDesk\AnyDesk.exe"" --uninstall"], change.Contents);
        Assert.StartsWith("Remove AnyDesk from this PC.", change.Description);
        Assert.Contains("AnyDesk.exe", change.TechnicalDetail);
        Assert.True(ProtectionGuard.Allows(change));
    }

    [Fact]
    public async Task Plans_nothing_for_an_app_it_will_not_remove()
    {
        var app = ScamHelpSamples.RemovableAnyDesk with { Root = RegistryRoot.CurrentUser };

        Assert.Empty(await new RemoveRemoteToolFix(app).PlanAsync(Catalog[RemoveRemoteToolFix.FixId], CancellationToken.None));
    }

    [Fact]
    public void Wording_names_the_app()
    {
        var named = RemoveRemoteToolFix.Named(Catalog[RemoveRemoteToolFix.FixId], "TeamViewer");

        Assert.Equal("Remove TeamViewer", named.ButtonLabel);
        Assert.Equal("Remove TeamViewer", named.Title);
        Assert.Contains("TeamViewer", named.DoneText);
        Assert.Contains("TeamViewer", named.FailedText);
        Assert.DoesNotContain("{name}", named.TextFor("remove").Text);
    }

    [Fact]
    public async Task Preview_says_it_cannot_be_undone()
    {
        var text = Catalog[RemoveRemoteToolFix.FixId];
        var changes = await new RemoveRemoteToolFix(ScamHelpSamples.RemovableAnyDesk).PlanAsync(text, CancellationToken.None);

        var preview = FixPreview.ForFix(Catalog.Common, text, changes, isDryRun: false);

        Assert.Equal(Catalog.Common.CantUndo, preview.Items[0].UndoNote);
        Assert.StartsWith("This can't be undone.", preview.Items[0].UndoNote);
    }

    [Theory]
    [InlineData(RegistryRoot.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\AnyDesk", "removed")]
    [InlineData(RegistryRoot.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run\AnyDesk", "removed")]
    [InlineData(RegistryRoot.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\", "removed")]
    [InlineData(RegistryRoot.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\A\B", "removed")]
    [InlineData(RegistryRoot.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\..\Run", "removed")]
    [InlineData(RegistryRoot.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\AnyDesk", "installed")]
    public void The_guard_only_allows_removing_an_app_listed_for_everyone(RegistryRoot root, string key, string to)
    {
        var change = new SettingChange
        {
            Key = "remove", Kind = ChangeKind.Uninstall, Root = root, RegistryKey = key, Target = "AnyDesk",
            From = SettingChange.Installed, To = to, Description = "Remove AnyDesk", Undo = UndoSupport.CantUndo,
        };

        Assert.False(ProtectionGuard.Allows(change));
    }

    [Fact]
    public async Task The_runner_removes_it_and_checks_it_has_gone_without_adding_it_to_the_undo_list()
    {
        using var temp = new TempDirectory();
        var text = Catalog[RemoveRemoteToolFix.FixId];
        var changes = await new RemoveRemoteToolFix(ScamHelpSamples.RemovableAnyDesk).PlanAsync(text, CancellationToken.None);
        var changer = new FakeChanger();
        var journal = new MemoryJournal();
        var log = new MemoryLog();
        var runner = new FixRunner(changer, journal, log, TimeProvider.System, dryRun: false, temp.Path);
        var preview = FixPreview.ForFix(Catalog.Common, text, changes, isDryRun: false);
        preview.Confirm();

        var result = await runner.ApplyAsync(preview);

        Assert.Equal(FixOutcome.Done, result.Outcome);
        Assert.Single(changer.Applied);
        Assert.Empty(changer.Backups);
        Assert.Empty(journal.Entries);
        Assert.True(log.Has(LogLevel.Info, "Done: Remove AnyDesk"));
    }

    [Fact]
    public async Task If_the_app_is_still_listed_afterwards_it_did_not_go_through()
    {
        using var temp = new TempDirectory();
        var text = Catalog[RemoveRemoteToolFix.FixId];
        var changes = await new RemoveRemoteToolFix(ScamHelpSamples.RemovableAnyDesk).PlanAsync(text, CancellationToken.None);
        var runner = new FixRunner(new FakeChanger { Ignore = true }, new MemoryJournal(), new MemoryLog(), TimeProvider.System, dryRun: false, temp.Path);
        var preview = FixPreview.ForFix(Catalog.Common, text, changes, isDryRun: false);
        preview.Confirm();

        Assert.Equal(FixOutcome.Failed, (await runner.ApplyAsync(preview)).Outcome);
    }

    [Fact]
    public async Task On_another_account_an_app_installed_only_for_the_signed_in_person_is_listed_but_not_removed_by_the_app()
    {
        var finder = ScamHelpSamples.FinderOnAnotherAccount(new FakeRegistry(), new FakeAccountApps("AnyDesk", "Notepad++"));

        var tool = Assert.Single(await finder.FindAsync(CancellationToken.None));

        Assert.Equal("AnyDesk", tool.Name);
        var install = Assert.Single(tool.Installs);
        Assert.Equal(@"PC\Pat", install.OtherAccount);
        Assert.False(install.CanRemove);
        Assert.Null(install.Command);
    }

    [Fact]
    public async Task An_app_installed_for_everyone_and_for_the_signed_in_person_keeps_the_removable_entry()
    {
        var registry = new FakeRegistry().Installed(RegistryRoot.LocalMachine, "AnyDesk", "AnyDesk", RemoteToolFinderTests.AnyDeskUninstall, use32: true);
        var finder = ScamHelpSamples.FinderOnAnotherAccount(registry, new FakeAccountApps("AnyDesk"));

        var install = Assert.Single(Assert.Single(await finder.FindAsync(CancellationToken.None)).Installs);

        Assert.True(install.CanRemove);
        Assert.Null(install.OtherAccount);
    }

    [Fact]
    public async Task If_the_signed_in_persons_list_cant_be_read_it_finds_what_it_can()
    {
        var registry = new FakeRegistry().Installed(RegistryRoot.LocalMachine, "AnyDesk", "AnyDesk", RemoteToolFinderTests.AnyDeskUninstall);
        var finder = ScamHelpSamples.FinderOnAnotherAccount(registry, FakeAccountApps.CantRead());

        Assert.Equal("AnyDesk", Assert.Single(await finder.FindAsync(CancellationToken.None)).Name);
    }

    [Fact]
    public void An_entry_from_another_account_is_never_removed_even_with_an_uninstaller()
    {
        var command = UninstallCommand.Parse(RemoteToolFinderTests.AnyDeskUninstall, ScamHelpSamples.Folders);
        Assert.NotNull(command);

        var app = new InstalledRemoteApp("AnyDesk", RegistryRoot.LocalMachine, "x", command, OtherAccount: @"PC\Pat");

        Assert.False(app.CanRemove);
    }
}
