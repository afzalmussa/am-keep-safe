using AMKeepSafe.Core.Browsers;
using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.ScamHelp;

namespace AMKeepSafe.Tests.ScamHelp;

public class ScamReportTests
{
    private static readonly ScamHelpText Text = ScamHelpText.LoadEmbedded();
    private static readonly CheckCatalog Checks = CheckCatalog.LoadEmbedded();
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 11, 40, 0, TimeSpan.Zero);

    private static readonly CheckResult FirewallOff = new("firewall", "Firewall", "allOff", CheckStatus.Problem, "The firewall is off.", [], [], ["Private networks: off"]);
    private static readonly CheckResult UpdatesGood = new("windows-update", "Windows Update", "upToDate", CheckStatus.Good, "Windows is up to date.", [], [], []);

    private static ReportInput Input(
        string description = "A pop-up told me to call Microsoft.",
        bool includeResults = true,
        SafetyCheckSnapshot? safety = null,
        BrowserCheckReport? browsers = null,
        IReadOnlyList<RemoteToolOnPc>? tools = null,
        string? situation = "A pop-up says my computer has a virus") =>
        new(situation, description, includeResults, safety, browsers, tools, "1.2.3", "Windows 11 Home 24H2", Now);

    private static string Build(ReportInput input) => ScamReport.Build(input, Text.Report.Lines, Checks.StatusLabels);

    [Fact]
    public void Starts_with_what_happened_in_the_persons_own_words()
    {
        var report = Build(Input());

        Assert.StartsWith("Report from AM Keep Safe" + Environment.NewLine, report);
        Assert.Contains("What happened: A pop-up says my computer has a virus", report);
        Assert.Contains("In their words:" + Environment.NewLine + "A pop-up told me to call Microsoft.", report);
        Assert.Contains("About this PC: AM Keep Safe 1.2.3 on Windows 11 Home 24H2.", report);
    }

    [Fact]
    public void Says_so_when_nothing_was_written_or_chosen()
    {
        var report = Build(Input(description: "   ", situation: null));

        Assert.Contains("(Nothing written.)", report);
        Assert.DoesNotContain("What happened:", report);
    }

    [Fact]
    public void Includes_the_check_results_worst_first_with_their_details()
    {
        var report = Build(Input(safety: new SafetyCheckSnapshot(Now, [UpdatesGood, FirewallOff])));

        var firewall = report.IndexOf("- Firewall: Needs your attention. The firewall is off.", StringComparison.Ordinal);
        var updates = report.IndexOf("- Windows Update: ", StringComparison.Ordinal);
        Assert.True(firewall >= 0, report);
        Assert.True(updates > firewall, report);
        Assert.Contains("Private networks: off", report);
    }

    [Fact]
    public void Says_which_checks_have_not_been_run()
    {
        var report = Build(Input());

        Assert.Contains(Text.Report.Lines.NoSafetyCheck, report);
        Assert.Contains(Text.Report.Lines.NoBrowserCheck, report);
        Assert.Contains("Remote control apps found: none", report);
    }

    [Fact]
    public void Includes_the_browser_check_by_browser()
    {
        var browsers = new BrowserCheckReport([new BrowserSection(Browser.Chrome, "Google Chrome", [FirewallOff with { CheckId = "chrome-search", Title = "Search engine" }])], "Note about the account.");

        var report = Build(Input(browsers: browsers));

        Assert.Contains("Browser check:", report);
        Assert.Contains("Note about the account.", report);
        Assert.Contains("- Google Chrome", report);
        Assert.Contains("  - Search engine: Needs your attention.", report);
    }

    [Fact]
    public void Lists_remote_control_apps_found()
    {
        var tools = new List<RemoteToolOnPc> { new("AnyDesk", true, []), new("TeamViewer", false, [ScamHelpSamples.RemovableAnyDesk]) };

        Assert.Contains("Remote control apps found: AnyDesk and TeamViewer", Build(Input(tools: tools)));
    }

    [Fact]
    public void Leaves_out_every_result_when_the_person_unticks_them()
    {
        var report = Build(Input(includeResults: false, safety: new SafetyCheckSnapshot(Now, [FirewallOff]), tools: [new("AnyDesk", true, [])]));

        Assert.DoesNotContain("Firewall", report);
        Assert.DoesNotContain("AnyDesk", report);
        Assert.DoesNotContain("Safety check", report);
        Assert.DoesNotContain("Remote control apps", report);
        Assert.Contains("About this PC:", report);
    }

    [Theory]
    [InlineData("My card is 4111 1111 1111 1111 thanks", "My card is [card number removed] thanks")]
    [InlineData("4111-1111-1111-1111", "[card number removed]")]
    [InlineData("4111111111111111", "[card number removed]")]
    [InlineData("Amex 378282246310005.", "Amex [card number removed].")]
    public void Card_numbers_are_removed(string typed, string expected)
    {
        Assert.Equal(expected, ScamReport.RemoveCardNumbers(typed, Text.Report.Lines.CardRemoved));
    }

    [Theory]
    [InlineData("Call 0300 123 2040 or 159")]
    [InlineData("Reference 1234567812345678")]
    [InlineData("Sort code 12-34-56, account 12345678")]
    [InlineData("Order ABC4111111111111111")]
    [InlineData("41111111111111110000")]
    public void Other_numbers_are_kept(string typed)
    {
        Assert.Equal(typed, ScamReport.RemoveCardNumbers(typed, "[removed]"));
    }

    [Fact]
    public void Card_numbers_are_removed_from_the_report_itself()
    {
        var report = Build(Input(description: "I typed 4111 1111 1111 1111 into the website."));

        Assert.DoesNotContain("4111", report);
        Assert.Contains("[card number removed]", report);
    }

    [Fact]
    public void Email_link_carries_the_whole_report_when_it_fits()
    {
        var link = ScamReport.EmailLink("contact@amsoftware.uk", "Report from AM Keep Safe", "Line one\nLine two & more?", "(Paste)", out var fits);

        Assert.True(fits);
        Assert.Equal("mailto:contact@amsoftware.uk?subject=Report%20from%20AM%20Keep%20Safe&body=Line%20one%0D%0ALine%20two%20%26%20more%3F", link);
    }

    [Fact]
    public void A_long_report_asks_to_be_pasted_instead()
    {
        var link = ScamReport.EmailLink("contact@amsoftware.uk", "Subject", new string('x', 3000), "(Paste the report here.)", out var fits);

        Assert.False(fits);
        Assert.EndsWith("body=%28Paste%20the%20report%20here.%29", link);
        Assert.True(link.Length <= ScamReport.MaxEmailLinkLength);
    }

    [Fact]
    public void Saved_reports_are_named_by_date_and_time()
    {
        var name = ScamReport.FileNameFor(Now);

        Assert.Matches(@"^AM Keep Safe report \d{4}-\d{2}-\d{2} \d{4}\.txt$", name);
    }
}
