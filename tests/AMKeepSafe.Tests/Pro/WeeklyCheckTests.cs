using System.Xml.Linq;
using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Configuration;
using AMKeepSafe.Core.Logging;
using AMKeepSafe.Core.Pro;
using AMKeepSafe.Tests.Support;
using static AMKeepSafe.Tests.Pro.ProSamples;

namespace AMKeepSafe.Tests.Pro;

public class WeeklyCheckTests
{
    private static readonly XNamespace Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    private static XElement Task(DateTimeOffset when) =>
        XDocument.Parse(WeeklyCheck.BuildTaskXml(@"C:\Program Files\AM Software\KeepSafe\AMKeepSafe.exe", "S-1-5-21-1-2-3-1001", when)).Root!;

    [Fact]
    public void The_task_runs_the_installed_copy_with_the_weekly_flag()
    {
        var exec = Task(DateTimeOffset.Now).Descendants(Ns + "Exec").Single();

        Assert.Equal(@"C:\Program Files\AM Software\KeepSafe\AMKeepSafe.exe", exec.Element(Ns + "Command")!.Value);
        Assert.Equal(AppOptions.WeeklyCheckFlag, exec.Element(Ns + "Arguments")!.Value);
    }

    [Fact]
    public void The_task_runs_weekly_from_a_week_after_it_was_turned_on_at_noon()
    {
        var wednesday = new DateTimeOffset(2026, 12, 23, 18, 30, 0, TimeSpan.Zero);
        var trigger = Task(wednesday).Descendants(Ns + "CalendarTrigger").Single();

        Assert.Equal("2026-12-30T12:00:00", trigger.Element(Ns + "StartBoundary")!.Value);
        Assert.Equal("Wednesday", trigger.Descendants(Ns + "DaysOfWeek").Single().Elements().Single().Name.LocalName);
        Assert.Equal("1", trigger.Descendants(Ns + "WeeksInterval").Single().Value);
    }

    [Fact]
    public void The_task_runs_as_the_signed_in_person_so_no_password_is_stored_and_catches_up_if_missed()
    {
        var task = Task(DateTimeOffset.Now);
        var principal = task.Descendants(Ns + "Principal").Single();

        Assert.Equal("S-1-5-21-1-2-3-1001", principal.Element(Ns + "UserId")!.Value);
        Assert.Equal("InteractiveToken", principal.Element(Ns + "LogonType")!.Value);
        Assert.Equal("HighestAvailable", principal.Element(Ns + "RunLevel")!.Value);
        Assert.Equal("true", task.Descendants(Ns + "StartWhenAvailable").Single().Value);
        Assert.Empty(task.Descendants(Ns + "Password"));
    }

    [Theory]
    [InlineData(null, "0.2.0", true)]
    [InlineData("0.1.0", "0.2.0", true)]
    [InlineData("0.2.0", "0.2.0", false)]
    [InlineData("0.3.0", "0.2.0", false)]
    [InlineData("0.1.0+abc", "0.2.0-beta", true)]
    public void The_installed_copy_is_replaced_only_by_a_newer_version(string? installed, string current, bool older)
    {
        Assert.Equal(older, WeeklyCheck.InstalledCopyIsOlder(installed, current));
    }

    [Theory]
    [InlineData("--weekly-check")]
    [InlineData("--WEEKLY-CHECK")]
    public void The_weekly_flag_is_read(string flag)
    {
        var options = AppOptions.Parse([flag]);

        Assert.True(options.WeeklyCheck);
        Assert.Empty(options.UnknownArguments);
        Assert.False(AppOptions.Parse([]).WeeklyCheck);
    }

    [Fact]
    public async Task Without_Pro_the_weekly_check_runs_nothing()
    {
        var log = new MemoryLog();
        var ran = false;
        var runner = new SafetyCheckRunner([new StubCheck("firewall", () => { ran = true; return "ok"; })], Catalog, log);
        var store = new MemoryHistoryStore();

        var outcome = await WeeklyCheckRun.RunAsync(() => false, runner, new CheckHistory(store, log), log);

        Assert.False(outcome.Ran);
        Assert.False(ran);
        Assert.Equal(0, store.Saves);
        Assert.True(log.Has(LogLevel.Warning, "Pro isn't on"));
    }

    [Fact]
    public async Task The_weekly_check_saves_the_results_and_reports_only_what_got_worse()
    {
        var log = new MemoryLog();
        var firewall = "ok";
        var backups = "nothingOn";
        var runner = new SafetyCheckRunner(
            [new StubCheck("firewall", () => firewall), new StubCheck("backups", () => backups), new StubCheck("smb1", () => "ok")], Catalog, log);
        var history = new CheckHistory(new MemoryHistoryStore(), log);

        var first = await WeeklyCheckRun.RunAsync(() => true, runner, history, log);
        Assert.Equal(["backups"], first.Worse.Select(w => w.CheckId));

        var same = await WeeklyCheckRun.RunAsync(() => true, runner, history, log);
        Assert.Empty(same.Worse);

        firewall = "allOff";
        backups = "ok";
        var changed = await WeeklyCheckRun.RunAsync(() => true, runner, history, log);

        Assert.True(changed.Ran);
        Assert.Equal(["firewall"], changed.Worse.Select(w => w.CheckId));
        Assert.Equal(3, history.Entries.Count);
        Assert.All(history.Entries, e => Assert.True(e.Weekly));
        Assert.Contains("Firewall", ProText.NoticeText(changed.Worse));
    }
}
