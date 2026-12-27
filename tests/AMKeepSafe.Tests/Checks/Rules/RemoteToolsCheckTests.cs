using System.Text;
using AMKeepSafe.Core.Browsers;
using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Checks.Rules;
using AMKeepSafe.Core.Platform;
using AMKeepSafe.Tests.Support;

namespace AMKeepSafe.Tests.Checks.Rules;

public class RemoteToolsCheckTests
{
    private static readonly RemoteToolList Shipped = RemoteToolList.LoadEmbedded();
    private static readonly RemoteToolsCheck.Settings Settings =
        CheckCatalog.LoadEmbedded()[RemoteToolsCheck.CheckId].ParametersAs<RemoteToolsCheck.Settings>();

    private static RemoteToolList Parse(string json) => RemoteToolList.Load(new MemoryStream(Encoding.UTF8.GetBytes(json)));

    [Fact]
    public void Finds_installed_tools_by_name_ignoring_capitals()
    {
        var found = Shipped.Find(["anydesk", "Microsoft Edge"], []);

        Assert.Equal([new FoundRemoteTool("AnyDesk", true, false)], found);
    }

    [Fact]
    public void Finds_portable_copies_that_are_only_running()
    {
        var found = Shipped.Find([], ["explorer.exe", "ANYDESK.EXE"]);

        Assert.Equal([new FoundRemoteTool("AnyDesk", false, true)], found);
    }

    [Fact]
    public void Installed_and_running_is_one_entry()
    {
        Assert.Equal([new FoundRemoteTool("TeamViewer", true, true)], Shipped.Find(["TeamViewer 15"], ["TeamViewer.exe"]));
    }

    [Fact]
    public void Quick_Assist_is_built_into_Windows_so_only_counts_while_open()
    {
        Assert.Empty(Shipped.Find(["Quick Assist"], []));
        Assert.Equal([new FoundRemoteTool("Quick Assist", false, true)], Shipped.Find([], ["QuickAssist.exe"]));
    }

    [Fact]
    public void Not_names_rule_out_other_products_from_the_same_company()
    {
        Assert.Empty(Shipped.Find(["LogMeIn Hamachi"], []));
        Assert.NotEmpty(Shipped.Find(["LogMeIn"], []));
    }

    [Fact]
    public void Nothing_found()
    {
        Assert.Equal(RemoteToolsCheck.NoneFound, RemoteToolsCheck.Evaluate([], Settings).Code);
    }

    [Fact]
    public void Found_tools_are_listed_in_everyday_words()
    {
        var outcome = RemoteToolsCheck.Evaluate(
            [new FoundRemoteTool("AnyDesk", true, false), new FoundRemoteTool("UltraViewer", false, true), new FoundRemoteTool("TeamViewer", true, true)],
            Settings);

        Assert.Equal(RemoteToolsCheck.Found, outcome.Code);
        Assert.Equal(["AnyDesk: installed", "UltraViewer: open right now", "TeamViewer: installed and open right now"], outcome.Items);
    }

    [Fact]
    public void Finding_tools_is_information_never_a_warning_and_never_calls_them_harmful()
    {
        var found = CheckCatalog.LoadEmbedded()[RemoteToolsCheck.CheckId].Outcomes[RemoteToolsCheck.Found];

        Assert.Equal(CheckStatus.Info, found.Status);
        Assert.DoesNotContain("malware", found.Summary, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("harmful", found.Summary, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("honest uses", found.Summary);
    }

    [Fact]
    public void Reads_installed_programs_for_all_users_and_both_32_and_64_bit()
    {
        const string uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        var registry = new FakeRegistry()
            .Set(RegistryRoot.LocalMachine, $@"{uninstall}\AnyDesk", "DisplayName", "AnyDesk")
            .Set(RegistryRoot.LocalMachine, $@"{uninstall}\{{1234}}", "DisplayName", "TeamViewer", use32BitView: true)
            .Set(RegistryRoot.CurrentUser, $@"{uninstall}\RustDesk", "DisplayName", "RustDesk")
            .AddKey(RegistryRoot.LocalMachine, $@"{uninstall}\NoName");

        Assert.Equal(["AnyDesk", "TeamViewer", "RustDesk"], RemoteToolsCheck.InstalledProgramNames(registry));
    }

    [Theory]
    [InlineData("""{ "tools": [ { "name": "" , "programs": ["x.exe"] } ] }""", "has no name")]
    [InlineData("""{ "tools": [ { "name": "X" } ] }""", "nothing to look for")]
    [InlineData("""{ "tools": [ { "name": "X", "installedNames": ["X"], "onlyWhenOpen": true } ] }""", "needs at least one program")]
    [InlineData("""{ "tools": [ { "name": "X", "programs": ["x"] } ] }""", "ending in .exe")]
    [InlineData("""{ "tools": [ { "name": "X", "programs": ["x.exe"] }, { "name": "x", "programs": ["y.exe"] } ] }""", "more than once")]
    public void Validation_catches_mistakes_in_the_list(string json, string expected)
    {
        Assert.Contains(Parse(json).Validate(), p => p.Contains(expected, StringComparison.Ordinal));
    }

    private const string Uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    private static readonly PcContext OtherAccount = new(false, @"PC\Admin", @"PC\Pat");

    private static Task<CheckOutcome> Run(FakeRegistry registry, ISignedInPersonApps? person, params string[] running) =>
        new RemoteToolsCheck(Shipped, registry, new FakeProcesses(running), person)
            .RunAsync(CheckCatalog.LoadEmbedded()[RemoteToolsCheck.CheckId], CancellationToken.None);

    private static SignedInPersonAppsReader Person(PcContext context, params string[] names) =>
        new(new FakePcContext(context), new FakeAccountApps(names));

    // Another account approved the prompt, and the signed-in person's list couldn't be read.
    private static readonly SignedInPersonAppsReader CantReadTheirs = new(new FakePcContext(OtherAccount), FakeAccountApps.CantRead());

    [Fact]
    public async Task On_another_account_an_app_installed_only_for_the_signed_in_person_is_found()
    {
        var outcome = await Run(new FakeRegistry(), Person(OtherAccount, "AnyDesk", "Notepad++"));

        Assert.Equal(RemoteToolsCheck.Found, outcome.Code);
        Assert.Equal(["AnyDesk: installed"], outcome.Items);
        Assert.Equal("", outcome.Values["accountNote"]);
        Assert.Contains(@"Also read the apps installed only for PC\Pat", outcome.Detail);
    }

    [Fact]
    public async Task An_app_in_both_lists_is_listed_once()
    {
        var registry = new FakeRegistry().Set(RegistryRoot.LocalMachine, $@"{Uninstall}\AnyDesk", "DisplayName", "AnyDesk");

        var outcome = await Run(registry, Person(OtherAccount, "anydesk"));

        Assert.Equal(["AnyDesk: installed"], outcome.Items);
    }

    [Fact]
    public async Task On_the_persons_own_account_nothing_changes()
    {
        var reader = new FakeAccountApps("AnyDesk");
        var person = new SignedInPersonAppsReader(new FakePcContext(new PcContext(false, @"PC\Pat", @"PC\Pat")), reader);

        var outcome = await Run(new FakeRegistry(), person);

        Assert.Equal(RemoteToolsCheck.NoneFound, outcome.Code);
        Assert.Equal(0, reader.Reads);
        Assert.Equal("No remote control programs found.", outcome.Detail);
    }

    [Fact]
    public async Task If_the_signed_in_persons_apps_cant_be_read_it_doesnt_say_none_were_found()
    {
        var catalog = CheckCatalog.LoadEmbedded();
        var outcome = await Run(new FakeRegistry(), CantReadTheirs);

        var shown = catalog.Render(catalog[RemoteToolsCheck.CheckId], outcome);

        Assert.Equal(RemoteToolsCheck.NoneFoundSignedInNotChecked, outcome.Code);
        Assert.Equal(CheckStatus.Info, shown.Status);
        Assert.Contains(@"running as PC\Admin, though, so it couldn't see apps installed only for PC\Pat", shown.Summary);
        Assert.Contains(shown.HowToFix, step => step.Contains(@"open Installed apps while PC\Pat is signed in", StringComparison.Ordinal));
    }

    [Fact]
    public async Task If_the_signed_in_persons_apps_cant_be_read_the_found_list_says_so()
    {
        var catalog = CheckCatalog.LoadEmbedded();
        var registry = new FakeRegistry().Set(RegistryRoot.LocalMachine, $@"{Uninstall}\AnyDesk", "DisplayName", "AnyDesk");

        var outcome = await Run(registry, CantReadTheirs);
        var summary = catalog.Render(catalog[RemoteToolsCheck.CheckId], outcome).Summary;

        Assert.Equal(RemoteToolsCheck.Found, outcome.Code);
        Assert.EndsWith(@"Scam help can remove it. AM Keep Safe is running as PC\Admin, so it couldn't see apps installed only for PC\Pat.", summary);
    }

    [Fact]
    public async Task Open_programs_are_still_found_whatever_the_account()
    {
        var outcome = await Run(new FakeRegistry(), CantReadTheirs, "AnyDesk.exe");

        Assert.Equal(RemoteToolsCheck.Found, outcome.Code);
        Assert.Equal(["AnyDesk: open right now"], outcome.Items);
    }

    [Fact]
    public void Without_an_account_reader_the_check_works_as_before()
    {
        var outcome = RemoteToolsCheck.Evaluate([new FoundRemoteTool("AnyDesk", true, false)], Settings);

        Assert.Equal("", outcome.Values["accountNote"]);
        Assert.Equal("Found 1.", outcome.Detail);
    }

    [Fact]
    public void The_shipped_list_includes_the_tools_named_in_the_brief()
    {
        var names = Shipped.Tools.Select(t => t.Name).ToList();

        Assert.Subset(names.ToHashSet(), new HashSet<string> { "AnyDesk", "TeamViewer", "UltraViewer", "RustDesk", "Quick Assist" });
    }
}
