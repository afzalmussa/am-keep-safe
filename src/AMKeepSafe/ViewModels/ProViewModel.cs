using System.Collections.ObjectModel;
using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Features;
using AMKeepSafe.Core.Licensing;
using AMKeepSafe.Core.Logging;
using AMKeepSafe.Core.Platform;
using AMKeepSafe.Core.Pro;
using AMKeepSafe.Core.Text;
using AMKeepSafe.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AMKeepSafe.ViewModels;

/// <summary>Everything the Pro features need from the rest of the app.</summary>
public sealed record ProServices(
    CheckHistory History,
    IWeeklyCheckScheduler Weekly,
    IOutdatedApps Apps,
    FixCoordinator Fixes,
    SafetyCheckRunner Runner,
    IReportOutput Output,
    TimeProvider Time);

/// <summary>
/// The Pro tab. Every Pro feature lives here, and only here, so nothing about Pro ever appears
/// next to a red or amber result (trust rule 2). Each command checks the licence again before it runs.
/// </summary>
public sealed partial class ProViewModel : ObservableObject
{
    private readonly LicenceManager? _licence;
    private readonly ProServices _pro;
    private readonly SafetyCheckViewModel _safetyCheck;
    private readonly IShellLauncher _shell;
    private readonly IDialogService _dialogs;
    private readonly IAppLog _log;
    private readonly bool _dryRun;
    private readonly SynchronizationContext? _screen = SynchronizationContext.Current;
    private bool _loaded;

    public ProViewModel(LicenceManager? licence, ProServices pro, SafetyCheckViewModel safetyCheck, IShellLauncher shell, IDialogService dialogs, IAppLog log, bool dryRun)
    {
        _licence = licence;
        _pro = pro;
        _safetyCheck = safetyCheck;
        _shell = shell;
        _dialogs = dialogs;
        _log = log;
        _dryRun = dryRun;

        safetyCheck.Checked += snapshot =>
        {
            // The history is a Pro feature, so it's only kept while Pro is on.
            if (IsPro)
            {
                pro.History.Add(snapshot, weekly: false);
            }
        };
        pro.History.Changed += () => OnScreen(RefreshHistory);
        if (licence is not null)
        {
            licence.Changed += () => OnScreen(() =>
            {
                OnPropertyChanged(nameof(IsPro));
                OnPropertyChanged(nameof(IsFree));
                if (IsPro)
                {
                    _ = LoadAsync();
                }
            });
        }

        RefreshHistory();
    }

    public bool IsPro => _licence?.Current.IsPro ?? false;

    public bool IsFree => !IsPro;

    public string WeeklyWhatItDoes => ProText.WeeklyWhatItDoes;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWeeklyOff))]
    private bool _isWeeklyOn;

    public bool IsWeeklyOff => !IsWeeklyOn;

    [ObservableProperty]
    private string _weeklyStatus = ProText.WeeklyOff;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private bool _isBusy;

    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    private string _appsMessage = "";

    [ObservableProperty]
    private bool _isLookingForApps;

    public ObservableCollection<HistoryRowViewModel> History { get; } = [];

    public bool HasHistory => History.Count > 0;

    public bool HasNoHistory => History.Count == 0;

    public string HistoryEmpty => ProText.HistoryEmpty;

    public ObservableCollection<OutdatedAppViewModel> Apps { get; } = [];

    public bool HasApps => Apps.Count > 0;

    /// <summary>Reads whether the weekly check is on. Run when the window opens and when Pro is switched on.</summary>
    public async Task LoadAsync()
    {
        if (!IsPro && !_loaded)
        {
            return;
        }

        _loaded = true;
        try
        {
            ShowWeekly(await _pro.Weekly.GetStatusAsync().ConfigureAwait(true));
            await _pro.Weekly.KeepInstalledCopyUpToDateAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Warning("Couldn't read whether the weekly check is on.", ex);
        }
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task TurnOnWeeklyAsync()
    {
        if (!Allowed(Feature.ScheduledWeeklyCheck))
        {
            return;
        }

        _log.Info("User clicked to turn on the weekly check.");
        if (!_dialogs.Confirm(ProText.WeeklyOnTitle, $"{ProText.WeeklyWhatItDoes}\n\n{ProText.WeeklyCopyNote}", ProText.WeeklyOnButton, "Cancel"))
        {
            _log.Info("User decided not to turn on the weekly check.");
            return;
        }

        if (_dryRun)
        {
            _log.Info("Test mode: would turn on the weekly check.");
            _dialogs.ShowMessage("Test mode", "Nothing was changed. In test mode AM Keep Safe only writes what it would do to the log.");
            return;
        }

        await BusyAsync(async () =>
        {
            if (!await _pro.Weekly.TurnOnAsync().ConfigureAwait(true))
            {
                _dialogs.ShowMessage("That didn't go through", ProText.WeeklyCantTurnOn);
            }

            ShowWeekly(await _pro.Weekly.GetStatusAsync().ConfigureAwait(true));
        }).ConfigureAwait(true);
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task TurnOffWeeklyAsync()
    {
        // Turning it off is always allowed, even if Pro has ended, so nothing is left running.
        _log.Info("User clicked to turn off the weekly check.");
        if (_dryRun)
        {
            _log.Info("Test mode: would turn off the weekly check.");
            _dialogs.ShowMessage("Test mode", "Nothing was changed. In test mode AM Keep Safe only writes what it would do to the log.");
            return;
        }

        await BusyAsync(async () =>
        {
            if (!await _pro.Weekly.TurnOffAsync().ConfigureAwait(true))
            {
                _dialogs.ShowMessage("That didn't go through", ProText.WeeklyCantTurnOff);
            }

            ShowWeekly(await _pro.Weekly.GetStatusAsync().ConfigureAwait(true));
        }).ConfigureAwait(true);
    }

    [RelayCommand]
    private void ClearHistory()
    {
        if (_dialogs.Confirm(ProText.HistoryClearTitle, ProText.HistoryClearText, ProText.HistoryClearButton, "Cancel"))
        {
            _pro.History.Clear();
        }
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task FixEverythingAsync()
    {
        if (!Allowed(Feature.FixEverythingRecommended))
        {
            return;
        }

        if (_pro.Runner.LastRun is not { } last)
        {
            _dialogs.ShowMessage(ProText.FixAllTitle, ProText.FixAllNeedsCheck);
            return;
        }

        var chosen = FixEverything.Choose(last.Results, _pro.Fixes.FixesFor);
        if (chosen.Count == 0)
        {
            _log.Info("Fix everything: no recommended fixes for the last Safety check.");
            _dialogs.ShowMessage(ProText.FixAllTitle, ProText.FixAllNothing);
            return;
        }

        await BusyAsync(async () =>
        {
            var changed = await _pro.Fixes.RunAllAsync(chosen, ProText.FixAllTitle, ProText.FixAllNothing, ProText.FixAllDone, ProText.FixAllFailed).ConfigureAwait(true);
            if (changed)
            {
                await _safetyCheck.CheckCommand.ExecuteAsync(null).ConfigureAwait(true);
            }
        }).ConfigureAwait(true);
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task FindAppsAsync()
    {
        if (!Allowed(Feature.OutdatedApps))
        {
            return;
        }

        _log.Info("User asked to look for app updates.");
        IsLookingForApps = true;
        AppsMessage = ProText.AppsLooking;
        try
        {
            var result = await _pro.Apps.FindAsync().ConfigureAwait(true);
            Apps.Clear();
            foreach (var app in result.Apps)
            {
                Apps.Add(new OutdatedAppViewModel(app));
            }

            AppsMessage = result.Status switch
            {
                OutdatedAppsStatus.NoWinget => ProText.AppsNoWinget,
                OutdatedAppsStatus.CouldNotCheck => ProText.AppsCouldNotCheck,
                _ => result.Apps.Count == 0 ? ProText.AppsNone : ProText.AppsFound(result.Apps.Count),
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Error("Looking for app updates failed.", ex);
            AppsMessage = ProText.AppsCouldNotCheck;
        }
        finally
        {
            IsLookingForApps = false;
            OnPropertyChanged(nameof(HasApps));
        }
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task UpdateAppsAsync()
    {
        if (!Allowed(Feature.OutdatedApps))
        {
            return;
        }

        var selected = Apps.Where(a => a.IsSelected && a.CanUpdate).Select(a => a.App).ToList();
        if (selected.Count == 0)
        {
            return;
        }

        // Trust rule 4: the person sees exactly which apps will change, and that it can't be undone, first.
        if (!_dialogs.Confirm(ProText.AppsConfirmTitle, ProText.AppsConfirmText(selected), ProText.AppsConfirmButton, "Cancel"))
        {
            _log.Info("User decided not to update the apps.");
            return;
        }

        var failed = new List<string>();
        await BusyAsync(async () =>
        {
            foreach (var app in selected)
            {
                AppsMessage = $"Updating {app.Name}.";
                if (!await _pro.Apps.UpdateAsync(app).ConfigureAwait(true))
                {
                    failed.Add(app.Name);
                }
            }
        }).ConfigureAwait(true);

        _dialogs.ShowMessage(failed.Count == 0 ? "Done" : "Some apps didn't update", ProText.AppsResult(selected.Count - failed.Count, failed));
        await FindAppsAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private void MakeReport()
    {
        if (!Allowed(Feature.PrintableReport))
        {
            return;
        }

        if (_pro.Runner.LastRun is not { } last)
        {
            _dialogs.ShowMessage(ProText.ReportTitle, ProText.ReportNeedsCheck);
            return;
        }

        var html = SafetyReport.Build(last, _pro.History.Entries, _pro.Runner.Catalog);
        var path = _pro.Output.SaveToDocuments(SafetyReport.FileNameFor(_pro.Time.GetUtcNow()), html);
        if (path is null)
        {
            _dialogs.ShowMessage(ProText.ReportTitle, ProText.ReportSaveFailed);
            return;
        }

        _log.Info($"Made the printable report: {path}.");
        _shell.OpenFile(path);
        _dialogs.ShowMessage(ProText.ReportTitle, ProText.ReportSaved(path));
    }

    private bool Allowed(Feature feature)
    {
        if (FeatureCatalog.IsAvailable(feature, IsPro))
        {
            return true;
        }

        _log.Info($"{feature} needs Pro, which isn't on.");
        _dialogs.ShowMessage("AM Keep Safe Pro", ProText.NeedsPro);
        return false;
    }

    private void ShowWeekly(WeeklyCheckStatus status)
    {
        IsWeeklyOn = status.IsOn;
        WeeklyStatus = status.IsOn ? ProText.WeeklyOn(status.NextRun) : ProText.WeeklyOff;
    }

    private void RefreshHistory()
    {
        History.Clear();
        foreach (var entry in _pro.History.Entries)
        {
            History.Add(new HistoryRowViewModel(FriendlyText.DateAndTime(entry.When.ToLocalTime()), ProText.DescribeEntry(entry), entry.ToLookAt.Count > 0));
        }

        OnPropertyChanged(nameof(HasHistory));
        OnPropertyChanged(nameof(HasNoHistory));
    }

    private async Task BusyAsync(Func<Task> work)
    {
        IsBusy = true;
        try
        {
            await work().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OnScreen(Action action)
    {
        if (_screen is null || SynchronizationContext.Current == _screen)
        {
            action();
        }
        else
        {
            _screen.Post(_ => action(), null);
        }
    }
}

/// <param name="HadSomethingToLookAt">Shown with a small marker, never a count.</param>
public sealed record HistoryRowViewModel(string When, string Description, bool HadSomethingToLookAt);

public sealed partial class OutdatedAppViewModel(OutdatedApp app) : ObservableObject
{
    public OutdatedApp App => app;

    public string Name => app.Name;

    public string Versions => $"{app.Installed} to {app.Available}";

    public bool CanUpdate => app.CanUpdate;

    public string Note => app.CanUpdate ? "" : ProText.AppsCantUpdate;

    [ObservableProperty]
    private bool _isSelected = app.CanUpdate;
}
