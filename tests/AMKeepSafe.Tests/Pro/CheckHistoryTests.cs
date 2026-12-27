using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Pro;
using AMKeepSafe.Tests.Support;
using static AMKeepSafe.Tests.Pro.ProSamples;

namespace AMKeepSafe.Tests.Pro;

public class CheckHistoryTests
{
    private static readonly DateTimeOffset Monday = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Something_becoming_worth_a_look_is_worse_and_being_fixed_is_better()
    {
        var before = Entry(Monday, Item("firewall", CheckStatus.Good), Item("backups", CheckStatus.Attention), Item("smb1", CheckStatus.Attention));
        var after = Entry(Monday.AddDays(7), Item("firewall", CheckStatus.Problem), Item("backups", CheckStatus.Good), Item("smb1", CheckStatus.Attention));

        var changes = HistoryComparison.Compare(before, after);

        Assert.Equal(2, changes.Count);
        Assert.Equal(("firewall", HistoryChangeKind.Worse), (changes[0].CheckId, changes[0].Kind));
        Assert.Equal(("backups", HistoryChangeKind.Better), (changes[1].CheckId, changes[1].Kind));
    }

    [Fact]
    public void Amber_to_red_is_worse_and_red_to_amber_is_better()
    {
        var changes = HistoryComparison.Compare(
            Entry(Monday, Item("firewall", CheckStatus.Attention), Item("backups", CheckStatus.Problem)),
            Entry(Monday, Item("firewall", CheckStatus.Problem), Item("backups", CheckStatus.Attention)));

        Assert.Contains(changes, c => c.CheckId == "firewall" && c.Kind == HistoryChangeKind.Worse);
        Assert.Contains(changes, c => c.CheckId == "backups" && c.Kind == HistoryChangeKind.Better);
    }

    [Fact]
    public void A_check_that_could_not_run_this_time_or_last_time_is_never_a_change()
    {
        var changes = HistoryComparison.Compare(
            Entry(Monday, Item("firewall", CheckStatus.Unknown), Item("backups", CheckStatus.Attention)),
            Entry(Monday, Item("firewall", CheckStatus.Problem), Item("backups", CheckStatus.Unknown)));

        Assert.Empty(changes);
    }

    [Fact]
    public void The_first_check_counts_everything_worth_a_look_as_new()
    {
        var changes = HistoryComparison.Compare(null, Entry(Monday, Item("firewall", CheckStatus.Problem), Item("backups", CheckStatus.Good)));

        Assert.Equal("firewall", Assert.Single(changes).CheckId);
    }

    [Fact]
    public void Entries_describe_what_was_worth_a_look_without_counting()
    {
        var entry = Entry(Monday, Item("Backups", CheckStatus.Attention), Item("Firewall", CheckStatus.Problem), Item("Old file sharing", CheckStatus.Good));

        Assert.Equal(["Firewall", "Backups"], entry.ToLookAt);
        Assert.Equal("Worth a look: Firewall, Backups", ProText.DescribeEntry(entry));
        Assert.Equal("Nothing to look at (weekly check)", ProText.DescribeEntry(new HistoryEntry(Monday, true, [])));
    }

    [Fact]
    public void Adding_saves_newest_first_and_compares_with_the_one_before()
    {
        var store = new MemoryHistoryStore { Saved = [Entry(Monday, Item("firewall", CheckStatus.Good))] };
        var history = new CheckHistory(store, new MemoryLog());
        var snapshot = new SafetyCheckSnapshot(Monday.AddDays(7), [new CheckResult("firewall", "Firewall", "allOff", CheckStatus.Problem, "Off.", [], [], [])]);

        var changes = history.Add(snapshot, weekly: true);

        Assert.Equal(HistoryChangeKind.Worse, Assert.Single(changes).Kind);
        Assert.Equal(2, store.Saved.Count);
        Assert.Equal(Monday.AddDays(7), history.Latest!.When);
        Assert.True(history.Latest.Weekly);
    }

    [Fact]
    public void Only_the_newest_entries_are_kept()
    {
        var store = new MemoryHistoryStore { Saved = Enumerable.Range(0, CheckHistory.MaxEntries).Select(i => Entry(Monday.AddDays(-i))).ToList() };
        var history = new CheckHistory(store, new MemoryLog());

        history.Add(new SafetyCheckSnapshot(Monday.AddDays(1), []), weekly: false);

        Assert.Equal(CheckHistory.MaxEntries, store.Saved.Count);
        Assert.Equal(Monday.AddDays(1), store.Saved[0].When);
        Assert.DoesNotContain(store.Saved, e => e.When == Monday.AddDays(-(CheckHistory.MaxEntries - 1)));
    }

    [Fact]
    public void Clearing_empties_the_history()
    {
        var store = new MemoryHistoryStore { Saved = [Entry(Monday)] };
        var history = new CheckHistory(store, new MemoryLog());

        history.Clear();

        Assert.Empty(history.Entries);
        Assert.Empty(store.Saved);
    }

    [Fact]
    public void The_file_store_round_trips_and_a_broken_file_starts_again()
    {
        using var folder = new TempDirectory();
        var path = Path.Combine(folder.Path, "sub", "history.json");
        var log = new MemoryLog();
        var store = new JsonCheckHistoryStore(path, log);
        Assert.Empty(store.Load());

        var entry = new HistoryEntry(Monday, true, [new HistoryItem("firewall", "Firewall", CheckStatus.Problem, "Off.")]);
        store.Save([entry]);

        var loaded = Assert.Single(store.Load());
        Assert.Equal(entry.When, loaded.When);
        Assert.True(loaded.Weekly);
        Assert.Equal(entry.Items, loaded.Items);
        Assert.Contains("\"Problem\"", File.ReadAllText(path));

        File.WriteAllText(path, "{ not json");
        Assert.Empty(store.Load());
        Assert.True(log.Has(AMKeepSafe.Core.Logging.LogLevel.Warning, "couldn't be read"));
    }
}
