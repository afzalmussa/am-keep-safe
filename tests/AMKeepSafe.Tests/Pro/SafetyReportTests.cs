using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Pro;
using AMKeepSafe.Core.Wording;
using static AMKeepSafe.Tests.Pro.ProSamples;

namespace AMKeepSafe.Tests.Pro;

public class SafetyReportTests
{
    private static readonly DateTimeOffset When = new(2026, 12, 27, 14, 5, 0, TimeSpan.Zero);

    private static SafetyCheckSnapshot Snapshot() => new(When,
    [
        Catalog.Render(Catalog.Checks[0], new CheckOutcome("allOff")),
        Catalog.Render(Catalog.Checks[1], new CheckOutcome("nothingOn")),
        Catalog.Render(Catalog.Checks[2], new CheckOutcome("ok")),
    ]);

    [Fact]
    public void Lists_every_result_most_important_first_with_what_to_do()
    {
        var html = SafetyReport.Build(Snapshot(), [], Catalog);

        Assert.True(html.IndexOf("Firewall", StringComparison.Ordinal) < html.IndexOf("Backups", StringComparison.Ordinal));
        Assert.True(html.IndexOf("Backups", StringComparison.Ordinal) < html.IndexOf("Old file sharing", StringComparison.Ordinal));
        Assert.Contains("Needs attention: Firewall", html);
        Assert.Contains("Turn it on.", html);
        Assert.Contains("Some things are worth a look.", html);
        Assert.Contains(System.Net.WebUtility.HtmlEncode(ProText.ReportLimits), html);
    }

    [Fact]
    public void Text_is_escaped_so_a_name_cant_change_the_page()
    {
        var html = SafetyReport.Build(Snapshot(), [], Catalog);

        Assert.Contains("No backups &lt;yet&gt; &amp; more.", html);
        Assert.DoesNotContain("<yet>", html);
    }

    [Fact]
    public void Earlier_checks_are_listed_but_not_the_same_one_again()
    {
        var history = new[]
        {
            new HistoryEntry(When, false, []),
            new HistoryEntry(When.AddDays(-7), true, [Item("Firewall", CheckStatus.Problem)]),
        };

        var html = SafetyReport.Build(Snapshot(), history, Catalog);

        Assert.Contains(ProText.ReportHistoryHeading, html);
        Assert.Contains("Worth a look: Firewall (weekly check)", html);
        Assert.DoesNotContain("Nothing to look at", html);
    }

    [Fact]
    public void Without_history_there_is_no_earlier_checks_section()
    {
        Assert.DoesNotContain(ProText.ReportHistoryHeading, SafetyReport.Build(Snapshot(), [], Catalog));
    }

    [Fact]
    public void The_file_name_has_the_date_and_no_characters_windows_refuses()
    {
        var name = SafetyReport.FileNameFor(When);

        Assert.StartsWith("AM Keep Safe report 2026-12-27", name);
        Assert.EndsWith(".html", name);
        Assert.Equal(-1, name.IndexOfAny(Path.GetInvalidFileNameChars().Concat([':', '/', '\\', '*', '?']).ToArray()));
    }

    [Fact]
    public void Pro_text_passes_the_wording_rules()
    {
        var samples = new[]
        {
            ProText.WeeklyOn(When), ProText.NoticeText([new HistoryChange("f", "Firewall", HistoryChangeKind.Worse, null, CheckStatus.Problem)]),
            ProText.AppsFound(1), ProText.AppsFound(4), ProText.AppsResult(2, []), ProText.AppsResult(1, ["Zoom"]),
            ProText.AppsConfirmText([new OutdatedApp("Zoom", "Zoom.Zoom", "5", "6", "winget", true)]), ProText.ReportSaved(@"C:\Users\A\Documents\r.html"),
        };

        Assert.All(samples, s => Assert.Empty(WordingRules.Check(s)));
    }
}
