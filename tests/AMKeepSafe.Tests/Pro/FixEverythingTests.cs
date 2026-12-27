using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Fixes;
using AMKeepSafe.Core.Pro;

namespace AMKeepSafe.Tests.Pro;

public class FixEverythingTests
{
    private static readonly FixCatalog Fixes = FixCatalog.LoadEmbedded();

    private static CheckResult Result(string checkId, string outcome, CheckStatus status) => new(checkId, checkId, outcome, status, "", [], [], []);

    private static IReadOnlyList<FixDefinition> Choose(params CheckResult[] results) => FixEverything.Choose(results, Fixes.For);

    [Fact]
    public void Every_included_fix_exists_in_the_shipped_fixes()
    {
        Assert.All(FixEverything.Included, id => Assert.Contains(Fixes.Fixes, f => f.Id == id));
    }

    [Theory]
    [InlineData("defender-quick-scan")]
    [InlineData("remove-remote-tool")]
    [InlineData("remove-policies-edge")]
    [InlineData("remove-policies-chrome")]
    [InlineData("remove-policies-firefox")]
    public void Fixes_that_cant_be_undone_or_need_a_decision_are_left_out(string id)
    {
        Assert.DoesNotContain(id, FixEverything.Included);
    }

    [Fact]
    public void It_picks_the_fix_for_each_red_and_amber_result_and_skips_the_rest()
    {
        var chosen = Choose(
            Result("firewall", "allOff", CheckStatus.Problem),
            Result("smb1", "on", CheckStatus.Attention),
            Result("user-account-control", "ok", CheckStatus.Good),
            Result("remote-access-tools", "found", CheckStatus.Attention),
            Result("backups", "restoreOff", CheckStatus.Unknown));

        Assert.Equal(["firewall-on", "smb1-off"], chosen.Select(f => f.Id));
    }

    [Fact]
    public void For_Defender_it_turns_protection_on_rather_than_running_a_scan()
    {
        var chosen = Choose(Result("antivirus", "defenderRealTimeOff", CheckStatus.Problem));

        Assert.Equal("defender-real-time-on", Assert.Single(chosen).Id);
    }

    [Fact]
    public void Nothing_to_fix_chooses_nothing()
    {
        Assert.Empty(Choose(Result("firewall", "ok", CheckStatus.Good)));
    }
}
