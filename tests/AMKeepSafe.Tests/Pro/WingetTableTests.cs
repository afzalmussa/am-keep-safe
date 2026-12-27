using AMKeepSafe.Core.Pro;

namespace AMKeepSafe.Tests.Pro;

public class WingetTableTests
{
    private const string Sample =
        "   - \r   \\ \r" +
        "Name                               Id                          Version      Available    Source\n" +
        "-------------------------------------------------------------------------------------------------\n" +
        "Mozilla Firefox (x64 en-GB)        Mozilla.Firefox             133.0        134.0.1      winget\n" +
        "7-Zip 23.01 (x64)                  7zip.7zip                   23.01        24.09        winget\n" +
        "Some Really Long App Name That Go… Vendor.SomeReallyLongAppNa… 1.0          2.0          winget\n" +
        "3 upgrades available.\n" +
        "\n" +
        "The following packages have an upgrade available, but require explicit targeting for upgrade:\n" +
        "Name    Id           Version  Available Source\n" +
        "-----------------------------------------------\n" +
        "Pinned  Pinned.App   1.0      1.1       winget\n";

    [Fact]
    public void Reads_each_app_from_the_table()
    {
        var apps = WingetTable.ParseUpgrades(Sample)!;

        Assert.Equal(3, apps.Count);
        Assert.Equal(new OutdatedApp("Mozilla Firefox (x64 en-GB)", "Mozilla.Firefox", "133.0", "134.0.1", "winget", true), apps[0]);
        Assert.Equal("7zip.7zip", apps[1].Id);
        Assert.Equal("24.09", apps[1].Available);
    }

    [Fact]
    public void An_id_cut_short_by_winget_is_listed_but_never_updated()
    {
        var cut = WingetTable.ParseUpgrades(Sample)![2];

        Assert.False(cut.CanUpdate);
        Assert.Equal("Some Really Long App Name That Go", cut.Name);
    }

    [Fact]
    public void Apps_that_need_explicit_targeting_are_left_alone()
    {
        Assert.DoesNotContain(WingetTable.ParseUpgrades(Sample)!, a => a.Id == "Pinned.App");
    }

    [Fact]
    public void Column_positions_come_from_the_header_whatever_the_language()
    {
        var german =
            "Name             ID                Version  Verfügbar Quelle\n" +
            "-------------------------------------------------------------\n" +
            "Notepad++ (64)   Notepad++.Notepad++ 8.6    8.7       winget\n";

        // The id runs into the next column here, as winget does when an id is long. It must not be guessed at.
        var apps = WingetTable.ParseUpgrades(german)!;
        Assert.All(apps, a => Assert.False(a.CanUpdate && a.Id.Contains(' ', StringComparison.Ordinal)));

        var tidy =
            "Name             ID                   Version  Verfügbar Quelle\n" +
            "----------------------------------------------------------------\n" +
            "Notepad++ (64)   Notepad++.Notepad++  8.6      8.7       winget\n";
        Assert.Equal("Notepad++.Notepad++", Assert.Single(WingetTable.ParseUpgrades(tidy)!).Id);
    }

    [Fact]
    public void Nothing_to_update_is_an_empty_list_and_an_unreadable_answer_is_null()
    {
        Assert.Empty(WingetTable.ParseUpgrades("No installed package found matching input criteria.\n")!);
        Assert.Empty(WingetTable.ParseUpgrades("No available upgrade found.\n")!);
        Assert.Null(WingetTable.ParseUpgrades("Something else entirely\n"));
        Assert.Null(WingetTable.ParseUpgrades(""));
    }

    [Theory]
    [InlineData("Mozilla.Firefox", true)]
    [InlineData("9NBLGGH4NNS1", true)]
    [InlineData("Notepad++.Notepad++", true)]
    [InlineData("Bad Id", false)]
    [InlineData("x;calc", false)]
    [InlineData("\"quoted\"", false)]
    [InlineData("-flag", false)]
    [InlineData("", false)]
    public void Only_plain_ids_are_ever_passed_back_to_winget(string id, bool safe)
    {
        Assert.Equal(safe, WingetTable.IsSafeId(id));
    }
}
