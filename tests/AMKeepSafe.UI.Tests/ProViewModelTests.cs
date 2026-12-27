using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Checks.Rules;
using AMKeepSafe.Core.Fixes;
using AMKeepSafe.Core.Licensing;
using AMKeepSafe.Core.Pro;
using AMKeepSafe.ViewModels;

namespace AMKeepSafe.UI.Tests;

internal sealed class FakeWeeklyScheduler : IWeeklyCheckScheduler
{
    public bool IsOn { get; set; }

    public bool Works { get; set; } = true;

    public int TurnOns { get; private set; }

    public int TurnOffs { get; private set; }

    public Task<WeeklyCheckStatus> GetStatusAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new WeeklyCheckStatus(IsOn, IsOn ? new DateTimeOffset(2027, 1, 3, 12, 0, 0, TimeSpan.Zero) : null, null));

    public Task<bool> TurnOnAsync(CancellationToken cancellationToken = default)
    {
        TurnOns++;
        IsOn = Works;
        return Task.FromResult(Works);
    }

    public Task<bool> TurnOffAsync(CancellationToken cancellationToken = default)
    {
        TurnOffs++;
        IsOn = !Works;
        return Task.FromResult(Works);
    }

    public Task KeepInstalledCopyUpToDateAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}

internal sealed class FakeOutdatedApps : IOutdatedApps
{
    public OutdatedAppsResult Result { get; set; } = new(OutdatedAppsStatus.Found,
    [
        new OutdatedApp("Mozilla Firefox", "Mozilla.Firefox", "133.0", "134.0", "winget", true),
        new OutdatedApp("Zoom", "Zoom.Zoom", "5.0", "6.0", "winget", true),
        new OutdatedApp("Some Long Na", "Vendor.SomeLon\u2026", "1.0", "2.0", "winget", false),
    ]);

    public int Finds { get; private set; }

    public List<string> Updated { get; } = [];

    public HashSet<string> Failing { get; } = [];

    public Task<OutdatedAppsResult> FindAsync(CancellationToken cancellationToken = default)
    {
        Finds++;
        return Task.FromResult(Result);
    }

    public Task<bool> UpdateAsync(OutdatedApp app, CancellationToken cancellationToken = default)
    {
        Updated.Add(app.Id);
        return Task.FromResult(!Failing.Contains(app.Id));
    }
}

internal sealed class MemoryHistory : ICheckHistoryStore
{
    public List<HistoryEntry> Saved { get; } = [];

    public IReadOnlyList<HistoryEntry> Load() => Saved.ToList();

    public void Save(IReadOnlyList<HistoryEntry> entries)
    {
        Saved.Clear();
        Saved.AddRange(entries);
    }
}

public class ProViewModelTests
{
    private readonly FixFlow _flow = new();
    private readonly FakeWeeklyScheduler _weekly = new();
    private readonly FakeOutdatedApps _apps = new();
    private readonly FakeReportOutput _output = new();
    private readonly MemoryHistory _store = new();

    private (ProViewModel Pro, SafetyCheckViewModel SafetyCheck, SafetyCheckRunner Runner) Create(bool pro = true, bool dryRun = false)
    {
        var licence = new LicenceManager(new ScriptedLicenceService(), new MemoryStore(), _flow.Log, developerMode: pro);
        var runner = _flow.CheckRunner();
        var safetyCheck = _flow.SafetyCheck(runner);
        var services = new ProServices(new CheckHistory(_store, _flow.Log), _weekly, _apps, _flow.Coordinator, runner, _output, TimeProvider.System);
        return (new ProViewModel(licence, services, safetyCheck, _flow.Shell, _flow.Dialogs, _flow.Log, dryRun), safetyCheck, runner);
    }

    [Fact]
    public async Task Without_Pro_nothing_runs_and_no_history_is_kept()
    {
        var (pro, safetyCheck, _) = Create(pro: false);
        await safetyCheck.CheckCommand.ExecuteAsync(null);

        await pro.FindAppsCommand.ExecuteAsync(null);
        await pro.TurnOnWeeklyCommand.ExecuteAsync(null);
        await pro.FixEverythingCommand.ExecuteAsync(null);
        pro.MakeReportCommand.Execute(null);

        Assert.False(pro.IsPro);
        Assert.True(pro.IsFree);
        Assert.Equal(0, _apps.Finds);
        Assert.Equal(0, _weekly.TurnOns);
        Assert.Empty(_flow.Dialogs.Previews);
        Assert.Empty(_output.Saved);
        Assert.Empty(_store.Saved);
        Assert.All(_flow.Dialogs.Messages, m => Assert.Equal(ProText.NeedsPro, m.Message));
    }

    [Fact]
    public async Task With_Pro_each_Safety_check_is_saved_to_the_history()
    {
        var (pro, safetyCheck, _) = Create();
        Assert.True(pro.HasNoHistory);

        await safetyCheck.CheckCommand.ExecuteAsync(null);
        await safetyCheck.CheckCommand.ExecuteAsync(null);

        Assert.Equal(2, _store.Saved.Count);
        Assert.Equal(2, pro.History.Count);
        Assert.StartsWith("Worth a look: ", pro.History[0].Description);
        Assert.True(pro.History[0].HadSomethingToLookAt);
    }

    [Fact]
    public async Task Clearing_the_history_asks_first()
    {
        var (pro, safetyCheck, _) = Create();
        await safetyCheck.CheckCommand.ExecuteAsync(null);

        _flow.Dialogs.YesAnswer = false;
        pro.ClearHistoryCommand.Execute(null);
        Assert.Single(pro.History);

        _flow.Dialogs.YesAnswer = true;
        pro.ClearHistoryCommand.Execute(null);
        Assert.Empty(pro.History);
        Assert.True(pro.HasNoHistory);
    }

    [Fact]
    public async Task Fix_everything_needs_a_Safety_check_first()
    {
        var (pro, _, _) = Create();

        await pro.FixEverythingCommand.ExecuteAsync(null);

        Assert.Equal(ProText.FixAllNeedsCheck, Assert.Single(_flow.Dialogs.Messages).Message);
        Assert.Empty(_flow.Dialogs.Previews);
    }

    [Fact]
    public async Task Fix_everything_shows_every_change_in_one_preview_then_checks_again()
    {
        var (pro, safetyCheck, runner) = Create();
        await safetyCheck.CheckCommand.ExecuteAsync(null);

        await pro.FixEverythingCommand.ExecuteAsync(null);

        var preview = Assert.Single(_flow.Dialogs.Previews);
        Assert.Equal(ProText.FixAllTitle, preview.Title);
        Assert.Contains(preview.Changes, c => c.Kind == ChangeKind.FirewallProfile && c.Target == "Public");
        Assert.Contains(preview.Changes, c => c.Target == "fDenyTSConnections");
        Assert.Equal("on", _flow.Changer.Get(ChangeKind.FirewallProfile, "Public"));
        Assert.Equal(CheckStatus.Good, runner.LastRun!.Results.Single(r => r.CheckId == FirewallCheck.CheckId).Status);
        Assert.Contains(_flow.Dialogs.Messages, m => m.Message.StartsWith(ProText.FixAllDone, StringComparison.Ordinal));
        Assert.Equal(2, _store.Saved.Count);
    }

    [Fact]
    public async Task Cancelling_fix_everything_changes_nothing()
    {
        var (pro, safetyCheck, _) = Create();
        await safetyCheck.CheckCommand.ExecuteAsync(null);
        _flow.Dialogs.ConfirmAnswer = false;

        await pro.FixEverythingCommand.ExecuteAsync(null);

        Assert.Single(_flow.Dialogs.Previews);
        Assert.Empty(_flow.Changer.Applied);
        Assert.Equal("off", _flow.Changer.Get(ChangeKind.FirewallProfile, "Public"));
    }

    [Fact]
    public async Task The_weekly_check_is_only_turned_on_after_saying_yes()
    {
        var (pro, _, _) = Create();
        await pro.LoadAsync();
        Assert.True(pro.IsWeeklyOff);

        _flow.Dialogs.YesAnswer = false;
        await pro.TurnOnWeeklyCommand.ExecuteAsync(null);
        Assert.Equal(0, _weekly.TurnOns);

        _flow.Dialogs.YesAnswer = true;
        await pro.TurnOnWeeklyCommand.ExecuteAsync(null);

        Assert.Equal(1, _weekly.TurnOns);
        Assert.True(pro.IsWeeklyOn);
        Assert.StartsWith("The weekly check is on. Next check: ", pro.WeeklyStatus);
        Assert.Contains(ProText.WeeklyCopyNote, _flow.Dialogs.Questions[^1]);
    }

    [Fact]
    public async Task In_test_mode_the_weekly_check_isnt_scheduled()
    {
        var (pro, _, _) = Create(dryRun: true);
        _flow.Dialogs.YesAnswer = true;

        await pro.TurnOnWeeklyCommand.ExecuteAsync(null);

        Assert.Equal(0, _weekly.TurnOns);
        Assert.Equal("Test mode", Assert.Single(_flow.Dialogs.Messages).Title);
    }

    [Fact]
    public async Task The_weekly_check_can_be_turned_off_even_after_Pro_has_ended()
    {
        _weekly.IsOn = true;
        var (pro, _, _) = Create(pro: false);

        await pro.TurnOffWeeklyCommand.ExecuteAsync(null);

        Assert.Equal(1, _weekly.TurnOffs);
        Assert.False(_weekly.IsOn);
    }

    [Fact]
    public async Task A_failure_to_schedule_is_explained()
    {
        _weekly.Works = false;
        var (pro, _, _) = Create();
        _flow.Dialogs.YesAnswer = true;

        await pro.TurnOnWeeklyCommand.ExecuteAsync(null);

        Assert.Equal(ProText.WeeklyCantTurnOn, Assert.Single(_flow.Dialogs.Messages).Message);
        Assert.False(pro.IsWeeklyOn);
    }

    [Fact]
    public async Task App_updates_are_listed_with_only_complete_ones_chosen()
    {
        var (pro, _, _) = Create();

        await pro.FindAppsCommand.ExecuteAsync(null);

        Assert.Equal(3, pro.Apps.Count);
        Assert.True(pro.HasApps);
        Assert.Equal(ProText.AppsFound(3), pro.AppsMessage);
        Assert.Equal([true, true, false], pro.Apps.Select(a => a.IsSelected));
        Assert.Equal(ProText.AppsCantUpdate, pro.Apps[2].Note);
        Assert.Equal("133.0 to 134.0", pro.Apps[0].Versions);
    }

    [Fact]
    public async Task Updating_apps_asks_first_and_updates_only_the_chosen_ones()
    {
        var (pro, _, _) = Create();
        await pro.FindAppsCommand.ExecuteAsync(null);
        pro.Apps[1].IsSelected = false;

        _flow.Dialogs.YesAnswer = false;
        await pro.UpdateAppsCommand.ExecuteAsync(null);
        Assert.Empty(_apps.Updated);
        Assert.Contains("Mozilla Firefox (133.0 to 134.0)", _flow.Dialogs.Questions[^1]);
        Assert.Contains("can't be undone", _flow.Dialogs.Questions[^1]);
        Assert.DoesNotContain("Zoom", _flow.Dialogs.Questions[^1]);

        _flow.Dialogs.YesAnswer = true;
        await pro.UpdateAppsCommand.ExecuteAsync(null);

        Assert.Equal(["Mozilla.Firefox"], _apps.Updated);
        Assert.Equal(ProText.AppsResult(1, []), _flow.Dialogs.Messages[^1].Message);
        Assert.Equal(2, _apps.Finds);
    }

    [Fact]
    public async Task An_app_that_doesnt_update_is_named()
    {
        _apps.Failing.Add("Zoom.Zoom");
        var (pro, _, _) = Create();
        await pro.FindAppsCommand.ExecuteAsync(null);
        _flow.Dialogs.YesAnswer = true;

        await pro.UpdateAppsCommand.ExecuteAsync(null);

        Assert.Equal(["Mozilla.Firefox", "Zoom.Zoom"], _apps.Updated);
        Assert.Contains("These didn't update: Zoom.", _flow.Dialogs.Messages[^1].Message);
    }

    [Theory]
    [InlineData(OutdatedAppsStatus.NoWinget, ProText.AppsNoWinget)]
    [InlineData(OutdatedAppsStatus.CouldNotCheck, ProText.AppsCouldNotCheck)]
    public async Task When_winget_cant_help_it_says_why(OutdatedAppsStatus status, string message)
    {
        _apps.Result = new OutdatedAppsResult(status, []);
        var (pro, _, _) = Create();

        await pro.FindAppsCommand.ExecuteAsync(null);

        Assert.Equal(message, pro.AppsMessage);
        Assert.False(pro.HasApps);
    }

    [Fact]
    public async Task The_report_is_saved_to_Documents_and_opened()
    {
        var (pro, safetyCheck, _) = Create();
        pro.MakeReportCommand.Execute(null);
        Assert.Equal(ProText.ReportNeedsCheck, Assert.Single(_flow.Dialogs.Messages).Message);

        await safetyCheck.CheckCommand.ExecuteAsync(null);
        pro.MakeReportCommand.Execute(null);

        var (fileName, html) = Assert.Single(_output.Saved);
        Assert.StartsWith("AM Keep Safe report ", fileName);
        Assert.Contains("Firewall", html);
        Assert.Equal([$@"C:\Users\Pat\Documents\{fileName}"], _flow.Shell.OpenedFiles);
    }

    [Fact]
    public async Task A_report_that_cant_be_saved_is_explained()
    {
        _output.SaveWorks = false;
        var (pro, safetyCheck, _) = Create();
        await safetyCheck.CheckCommand.ExecuteAsync(null);

        pro.MakeReportCommand.Execute(null);

        Assert.Equal(ProText.ReportSaveFailed, _flow.Dialogs.Messages[^1].Message);
        Assert.Empty(_flow.Shell.OpenedFiles);
    }
}
