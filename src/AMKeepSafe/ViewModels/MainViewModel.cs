using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Configuration;
using AMKeepSafe.Core.Licensing;
using AMKeepSafe.Core.Logging;
using AMKeepSafe.Core.Platform;
using AMKeepSafe.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AMKeepSafe.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly IAppLog _log;
    private readonly IShellLauncher _shell;
    private readonly IDialogService _dialogs;
    private readonly AppSettings _settings;
    private readonly LicenceManager? _licence;

    public MainViewModel(
        IAppLog log,
        IShellLauncher shell,
        IDialogService dialogs,
        AppSettings settings,
        AppOptions options,
        SafetyCheckViewModel? safetyCheck = null,
        UndoViewModel? undo = null,
        BrowserCheckViewModel? browserCheck = null,
        ScamHelpViewModel? scamHelp = null,
        LicenceManager? licence = null,
        ProViewModel? pro = null)
    {
        Pro = pro;
        _licence = licence;
        if (licence is not null)
        {
            licence.Changed += () =>
            {
                OnPropertyChanged(nameof(LicenceStatusText));
                OnPropertyChanged(nameof(LicenceDescription));
                OnPropertyChanged(nameof(IsPro));
                OnPropertyChanged(nameof(CanGetPro));
            };
        }

        ScamHelp = scamHelp;
        SafetyCheck = safetyCheck;
        Undo = undo;
        BrowserCheck = browserCheck;
        _log = log;
        _shell = shell;
        _dialogs = dialogs;
        _settings = settings;
        IsDryRun = options.DryRun;
    }

    /// <summary>The Safety check tab.</summary>
    public SafetyCheckViewModel? SafetyCheck { get; }

    /// <summary>The "Undo changes" window.</summary>
    public UndoViewModel? Undo { get; }

    /// <summary>The Browser check tab.</summary>
    public BrowserCheckViewModel? BrowserCheck { get; }

    /// <summary>The Pro features on the Pro tab. Only shown while Pro is on.</summary>
    public ProViewModel? Pro { get; }

    /// <summary>The Scam help tab.</summary>
    public ScamHelpViewModel? ScamHelp { get; }

    /// <summary>Which tab is showing, in the order of <see cref="AppTab"/>.</summary>
    [ObservableProperty]
    private int _selectedTab;

    /// <summary>Moves to a tab, for example when a result's button points to the Browser check.</summary>
    public void GoToTab(AppTab tab)
    {
        _log.Info($"Moving to the {tab} tab.");
        SelectedTab = (int)tab;
    }

    public string ProductName => AppInfo.ProductName;

    public string VersionText => $"Version {AppInfo.Version}";

    /// <summary>True when started with --dry-run. Nothing on the PC is changed, only logged.</summary>
    public bool IsDryRun { get; }

    public string LicenceStatusText => _licence is null ? "Free version" : LicenceText.Badge(_licence.Current);

    public bool IsPro => _licence?.Current.IsPro ?? false;

    /// <summary>A sentence about the licence for the Pro tab, such as "Pro is switched on for this PC."</summary>
    public string LicenceDescription => LicenceText.Describe(_licence?.Current ?? new LicenceStatus(LicenceState.Free, null));

    /// <summary>The header's "Get Pro" button shows on the free version when a checkout link is set up.</summary>
    public bool CanGetPro => !IsPro && _settings.HasCheckoutUrl;

    [RelayCommand]
    private void ViewLog()
    {
        _log.Info("User opened the log.");

        if (_shell.OpenFile(_log.CurrentLogFile) || _shell.OpenFolder(_log.LogDirectory))
        {
            return;
        }

        _dialogs.ShowMessage(
            "Couldn't open the log",
            $"The log couldn't be opened automatically. You can find it in this folder:\n\n{_log.LogDirectory}");
    }

    [RelayCommand]
    private void OpenUndo()
    {
        if (Undo is null)
        {
            return;
        }

        _log.Info("User opened the undo list.");
        Undo.Refresh();
        _dialogs.ShowUndo(Undo);
    }

    [RelayCommand]
    private void CheckForUpdates() => Open(AppLinks.Releases, "the updates page");

    [RelayCommand]
    private void ReportProblem() => Open(AppLinks.Issues, "the problem report page");

    [RelayCommand]
    private void GetHelp() => Open(AppLinks.Contact, "the help page");

    [RelayCommand]
    private void OpenWebsite() => Open(AppLinks.Website, "the AM Software website");

    [RelayCommand]
    private void EnterLicenceKey()
    {
        _log.Info("User opened the licence window.");
        _dialogs.ShowLicence();
    }

    /// <summary>
    /// Checks the licence online if it's due (every 7 days). Runs in the background when the window
    /// opens, so a slow or missing internet connection never holds up the app.
    /// </summary>
    public Task CheckLicenceInBackground()
    {
        if (_licence is null)
        {
            return Task.CompletedTask;
        }

        return Task.Run(async () =>
        {
            try
            {
                await _licence.CheckIfDueAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.Warning("The licence check didn't finish.", ex);
            }
        });
    }

    [RelayCommand]
    private void GetPro()
    {
        if (_settings.HasCheckoutUrl)
        {
            _log.Info("Opening the AM Keep Safe Pro checkout page.");
            Open(_settings.CheckoutUrl!, "the AM Keep Safe Pro page");
        }
    }

    private void Open(string url, string description)
    {
        if (!_shell.OpenUrl(url))
        {
            _dialogs.ShowMessage(
                "Couldn't open your web browser",
                $"We tried to open {description} but your web browser didn't start. You can type this address into your browser instead:\n\n{url}");
        }
    }
}
