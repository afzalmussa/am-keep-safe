using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Fixes;
using AMKeepSafe.Core.Platform;
using AMKeepSafe.ViewModels;

namespace AMKeepSafe.UI.Tests;

public class ScamHelpViewModelTests
{
    private const string AnyDeskUninstall = @"""C:\Program Files (x86)\AnyDesk\AnyDesk.exe"" --uninstall";

    [Fact]
    public void Nothing_is_chosen_until_the_person_picks_what_happened()
    {
        var vm = ScamHelpSamples.Empty();

        Assert.False(vm.HasSelection);
        Assert.All(vm.Situations, s => Assert.False(s.IsSelected));

        vm.SelectCommand.Execute(vm.Situations[1]);

        Assert.Same(vm.Situations[1], vm.Selected);
        Assert.Equal([false, true, false, false, false, false], vm.Situations.Select(s => s.IsSelected));
    }

    [Fact]
    public void A_situation_shows_its_steps_contacts_and_buttons()
    {
        var samples = new ScamHelpSamples();
        var popUp = samples.ViewModel().Situations.Single(s => s.Situation.Id == "pop-up");

        Assert.Equal(1, popUp.Steps[0].Number);
        Assert.Equal(["Report Fraud", "Police Scotland"], popUp.Contacts.Select(c => c.Name));
        Assert.Equal("Phone: 0300 123 2040", popUp.Contacts[0].PhoneText);
        Assert.True(popUp.Contacts[0].HasWebsite);

        popUp.Actions.Single().OpenCommand.Execute(null);
        Assert.Equal([AppTab.BrowserCheck], samples.TabsVisited);

        popUp.Contacts[0].Website!.OpenCommand.Execute(null);
        Assert.Equal(["https://www.reportfraud.police.uk"], samples.Shell.OpenedUrls);
    }

    [Fact]
    public void Contact_AM_Software_opens_the_contact_page()
    {
        var samples = new ScamHelpSamples();

        samples.ViewModel().HelpOffer.OpenCommand.Execute(null);

        Assert.Equal(["https://www.amsoftware.uk/contact"], samples.Shell.OpenedUrls);
    }

    [Fact]
    public Task Says_so_when_no_remote_control_apps_are_found() => WpfHost.RunAsync(async () =>
    {
        var vm = new ScamHelpSamples().ViewModel();
        Assert.Equal("Look for remote control apps", vm.CheckToolsButtonText);

        await vm.CheckToolsCommand.ExecuteAsync(null);

        Assert.Empty(vm.Tools);
        Assert.Equal(ScamHelpSamples.Text.RemoteTools.None, vm.ToolsMessage);
        Assert.Equal("Look again", vm.CheckToolsButtonText);
    });

    [Fact]
    public Task Lists_each_app_with_what_can_be_done_about_it() => WpfHost.RunAsync(async () =>
    {
        var samples = new ScamHelpSamples(running: "TeamViewer.exe")
            .Installed(RegistryRoot.LocalMachine, "AnyDesk", "AnyDesk", AnyDeskUninstall)
            .Installed(RegistryRoot.CurrentUser, "RustDesk", "RustDesk", @"C:\Users\Pat\AppData\Local\rustdesk\uninstall.exe");
        var vm = samples.ViewModel();

        await vm.CheckToolsCommand.ExecuteAsync(null);

        var anyDesk = vm.Tools.Single(t => t.Name == "AnyDesk");
        Assert.True(anyDesk.CanRemove);
        Assert.False(anyDesk.ShowCantRemove);
        Assert.Equal("Remove AnyDesk", anyDesk.RemoveLabel);
        Assert.Equal(ScamHelpSamples.Text.RemoteTools.Installed, anyDesk.StatusText);

        var rustDesk = vm.Tools.Single(t => t.Name == "RustDesk");
        Assert.False(rustDesk.CanRemove);
        Assert.True(rustDesk.ShowCantRemove);
        Assert.False(rustDesk.RemoveCommand.CanExecute(null));
        rustDesk.OpenInstalledAppsCommand.Execute(null);
        Assert.Equal([WindowsSettingsPage.InstalledApps], samples.Shell.OpenedSettings);

        var teamViewer = vm.Tools.Single(t => t.Name == "TeamViewer");
        Assert.False(teamViewer.CanRemove);
        Assert.False(teamViewer.ShowCantRemove);
        Assert.Equal(ScamHelpSamples.Text.RemoteTools.Open, teamViewer.StatusText);
    });

    [Fact]
    public Task Removing_an_app_shows_the_preview_runs_its_uninstaller_and_looks_again() => WpfHost.RunAsync(async () =>
    {
        var samples = new ScamHelpSamples().Installed(RegistryRoot.LocalMachine, "AnyDesk", "AnyDesk", AnyDeskUninstall);
        var vm = samples.ViewModel();
        await vm.CheckToolsCommand.ExecuteAsync(null);

        await vm.Tools.Single().RemoveCommand.ExecuteAsync(null);

        var preview = Assert.Single(samples.Dialogs.Previews);
        Assert.Equal("Remove AnyDesk", preview.Title);
        Assert.StartsWith("This can't be undone.", preview.Items[0].UndoNote);
        var change = Assert.Single(samples.Changer.Applied);
        Assert.Equal(ChangeKind.Uninstall, change.Kind);
        Assert.Equal([AnyDeskUninstall], change.Contents);
        Assert.Equal(("Done", "Done. AnyDesk has been removed from this PC."), samples.Dialogs.Messages.Single());
        Assert.Empty(vm.Tools);
        Assert.Equal(ScamHelpSamples.Text.RemoteTools.None, vm.ToolsMessage);
        Assert.Equal(["remote-access-tools"], samples.Refreshed);
    });

    [Fact]
    public Task Cancelling_the_preview_removes_nothing() => WpfHost.RunAsync(async () =>
    {
        var samples = new ScamHelpSamples().Installed(RegistryRoot.LocalMachine, "AnyDesk", "AnyDesk", AnyDeskUninstall);
        samples.Dialogs.ConfirmAnswer = false;
        var vm = samples.ViewModel();
        await vm.CheckToolsCommand.ExecuteAsync(null);

        await vm.Tools.Single().RemoveCommand.ExecuteAsync(null);

        Assert.Empty(samples.Changer.Applied);
        Assert.Single(vm.Tools);
        Assert.Empty(samples.Refreshed);
    });

    [Fact]
    public Task In_test_mode_nothing_is_removed() => WpfHost.RunAsync(async () =>
    {
        var samples = new ScamHelpSamples(dryRun: true).Installed(RegistryRoot.LocalMachine, "AnyDesk", "AnyDesk", AnyDeskUninstall);
        var vm = samples.ViewModel();
        await vm.CheckToolsCommand.ExecuteAsync(null);

        await vm.Tools.Single().RemoveCommand.ExecuteAsync(null);

        Assert.Empty(samples.Changer.Applied);
        Assert.Single(vm.Tools);
        Assert.Equal("Test mode", samples.Dialogs.Messages.Single().Title);
    });

    [Fact]
    public Task The_report_has_what_the_person_wrote_chose_and_found() => WpfHost.RunAsync(async () =>
    {
        var samples = new ScamHelpSamples().Installed(RegistryRoot.LocalMachine, "AnyDesk", "AnyDesk", AnyDeskUninstall);
        samples.SafetyCheck = new SafetyCheckSnapshot(ScamHelpSamples.Now, [new CheckResult("firewall", "Firewall", "allOff", CheckStatus.Problem, "The firewall is off.", [], [], [])]);
        var vm = samples.ViewModel();
        vm.SelectCommand.Execute(vm.Situations.Single(s => s.Situation.Id == "remote"));
        vm.Description = "Someone called and asked me to install AnyDesk.";
        await vm.CheckToolsCommand.ExecuteAsync(null);

        vm.SeeReportCommand.Execute(null);

        var report = Assert.Single(samples.Dialogs.Reports).Report;
        Assert.Contains("What happened: I let someone connect to my computer", report);
        Assert.Contains("Someone called and asked me to install AnyDesk.", report);
        Assert.Contains("- Firewall: Needs your attention. The firewall is off.", report);
        Assert.Contains("Remote control apps found: AnyDesk", report);
        Assert.Contains("AM Keep Safe 1.2.3 on Windows 11 Home 24H2", report);
        Assert.Empty(samples.Output.EmailLinks);
        Assert.Empty(samples.Output.Copied);
    });

    [Fact]
    public void Unticking_the_results_leaves_them_out()
    {
        var samples = new ScamHelpSamples();
        samples.SafetyCheck = new SafetyCheckSnapshot(ScamHelpSamples.Now, [new CheckResult("firewall", "Firewall", "allOff", CheckStatus.Problem, "The firewall is off.", [], [], [])]);
        var vm = samples.ViewModel();
        Assert.True(vm.IncludeResults);

        vm.IncludeResults = false;

        Assert.DoesNotContain("Firewall", vm.BuildReport());
    }

    [Fact]
    public void Email_opens_a_draft_to_AM_Software_with_the_report()
    {
        var samples = new ScamHelpSamples();
        var report = Report(samples, "Short report.");

        report.EmailCommand.Execute(null);

        var link = Assert.Single(samples.Output.EmailLinks);
        Assert.StartsWith("mailto:contact@amsoftware.uk?subject=Report%20from%20AM%20Keep%20Safe&body=Short%20report.", link);
        Assert.Contains("contact@amsoftware.uk", report.Message);
        Assert.Empty(samples.Output.Copied);
    }

    [Fact]
    public void A_long_report_is_copied_and_the_email_asks_for_it_to_be_pasted()
    {
        var samples = new ScamHelpSamples();
        var text = new string('x', 4000);
        var report = Report(samples, text);

        report.EmailCommand.Execute(null);

        Assert.Equal([text], samples.Output.Copied);
        Assert.EndsWith("body=%28Paste%20the%20report%20here.%29", samples.Output.EmailLinks.Single());
        Assert.StartsWith("The report is copied, ready to paste.", report.Message);
    }

    [Fact]
    public void If_the_email_does_not_open_the_report_is_copied_instead()
    {
        var samples = new ScamHelpSamples();
        samples.Output.EmailWorks = false;
        var report = Report(samples, "Short report.");

        report.EmailCommand.Execute(null);

        Assert.Equal(["Short report."], samples.Output.Copied);
        Assert.StartsWith("Your email didn't open.", report.Message);
    }

    [Fact]
    public void Copy_and_save_say_what_happened()
    {
        var samples = new ScamHelpSamples();
        var report = Report(samples, "Short report.");

        report.CopyCommand.Execute(null);
        Assert.Equal("The report is copied. Paste it into a message to contact@amsoftware.uk.", report.Message);

        report.SaveCommand.Execute(null);
        var (fileName, saved) = samples.Output.Saved.Single();
        Assert.Equal("Short report.", saved);
        Assert.Contains(fileName, report.Message);

        samples.Output.SaveWorks = false;
        samples.Output.CopyWorks = false;
        report.SaveCommand.Execute(null);
        Assert.Equal(ScamHelpSamples.Text.Report.SaveFailed, report.Message);
        report.CopyCommand.Execute(null);
        Assert.Equal(ScamHelpSamples.Text.Report.CopyFailed, report.Message);
    }

    private static ReportViewModel Report(ScamHelpSamples samples, string text) =>
        new(text, ScamHelpSamples.Text.Report, "contact@amsoftware.uk", samples.Output, samples.Log, TimeProvider.System);
}
