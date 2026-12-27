using System.Text.RegularExpressions;
using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Configuration;
using AMKeepSafe.Core.ScamHelp;

namespace AMKeepSafe.Tests.ScamHelp;

/// <summary>Checks on the real data/scam-help.json that ships in the app.</summary>
public partial class ScamHelpTextTests
{
    private static readonly ScamHelpText Text = ScamHelpText.LoadEmbedded();

    [Fact]
    public void Loads_with_no_problems()
    {
        Assert.Empty(Text.Validate());
    }

    [Fact]
    public void Covers_the_situations_people_most_often_need_help_with()
    {
        Assert.Equal(["pop-up", "remote", "money", "gift-cards", "call", "message"], Text.Situations.Select(s => s.Id));
    }

    [Fact]
    public void Someone_who_let_a_stranger_connect_is_told_to_disconnect_first_then_remove_the_app()
    {
        var steps = Text.Situations.Single(s => s.Id == "remote").Steps;

        Assert.StartsWith("Disconnect from the internet", steps[0]);
        Assert.Contains("Remote control apps on this PC", steps[1]);
    }

    [Fact]
    public void Money_and_calls_point_to_the_bank_first()
    {
        Assert.Equal("bank159", Text.Situations.Single(s => s.Id == "money").Contacts[0]);
        Assert.Equal("bank159", Text.Situations.Single(s => s.Id == "call").Contacts[0]);
    }

    // Trust rule 7: the app never asks for, and tells people never to share, passwords and codes.
    [Fact]
    public void The_report_warns_against_including_passwords_and_codes()
    {
        Assert.Contains("Don't include passwords, PINs or security codes", Text.Report.PrivacyNote);
    }

    // Trust rule 8: the report is only sent by the person's own choice.
    [Fact]
    public void The_report_says_nothing_is_sent_until_the_person_chooses()
    {
        Assert.Contains("before anything goes anywhere", Text.Report.Intro);
        Assert.Contains("Nothing has been sent", Text.Report.WindowIntro);
    }

    [Fact]
    public void Paid_help_from_AM_Software_goes_to_the_contact_page()
    {
        Assert.Equal(AppLinks.Contact, Text.AmSoftwareHelp.Url);
    }

    // Trust rules 2 and 10: Scam help is free and never mentions Pro or a licence.
    [Fact]
    public void Nothing_on_the_tab_mentions_Pro_or_a_licence()
    {
        var texts = Text.Situations.SelectMany(s => new[] { s.Title, s.Summary }.Concat(s.Steps).Concat(s.Actions.Select(a => a.Label)))
            .Concat(Text.Contacts.Select(c => c.Text))
            .Concat([Text.Intro, Text.RemoteTools.Intro, Text.Report.Intro, Text.AmSoftwareHelp.Text]);

        Assert.All(texts, t => Assert.False(ProOrLicence().IsMatch(t), $"Mentions Pro or a licence: \"{t}\""));
    }

    [Fact]
    public void Situation_buttons_only_move_between_tabs_or_open_secure_pages()
    {
        Assert.All(Text.Situations.SelectMany(s => s.Actions), a => Assert.True(a.AppTab is not null || a.Url?.StartsWith("https://", StringComparison.Ordinal) == true));
    }

    [Fact]
    public void Validate_finds_broken_links_between_situations_and_contacts()
    {
        var broken = Text with
        {
            Situations = [Text.Situations[0] with { Contacts = ["nobody"], Actions = [new CheckAction("Two things", Url: "http://example.com", AppTab: AppTab.Pro)] }],
            Contacts = [.. Text.Contacts, Text.Contacts[0]],
        };

        var problems = broken.Validate();

        Assert.Contains(problems, p => p.Contains("'nobody'", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("exactly one thing", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("isn't a secure https address", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("used more than once", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_needs_steps_and_secure_contact_links()
    {
        var broken = Text with
        {
            Situations = [Text.Situations[0] with { Steps = [] }],
            Contacts = [new ScamContact("x", "X", "Text", Url: "http://example.com", UrlLabel: "Open")],
        };

        var problems = broken.Validate();

        Assert.Contains(problems, p => p.Contains("at least one step", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("secure https url", StringComparison.Ordinal));
    }

    [GeneratedRegex(@"\bPro\b|\bupgrade\b|\blicen[cs]e\b|£", RegexOptions.IgnoreCase)]
    private static partial Regex ProOrLicence();
}
