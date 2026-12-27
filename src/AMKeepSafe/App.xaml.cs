using System.Windows;
using System.Windows.Threading;
using AMKeepSafe.Core.Browsers;
using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Checks.Rules;
using AMKeepSafe.Core.Configuration;
using AMKeepSafe.Core.Fixes;
using AMKeepSafe.Core.Licensing;
using AMKeepSafe.Core.Platform;
using AMKeepSafe.Core.Pro;
using AMKeepSafe.Core.ScamHelp;
using AMKeepSafe.Core.Logging;
using AMKeepSafe.Core.Undo;
using AMKeepSafe.Services;
using AMKeepSafe.ViewModels;
using AMKeepSafe.Views;
using AMKeepSafe.Windows.Browsers;
using AMKeepSafe.Windows.Checks;
using AMKeepSafe.Windows.Fixes;
using AMKeepSafe.Windows.Licensing;
using AMKeepSafe.Windows.Platform;
using AMKeepSafe.Windows.Pro;

namespace AMKeepSafe;

public partial class App : Application
{
    // Two copies running at once could try to change the same settings, so only one is allowed.
    private const string SingleInstanceName = @"Global\AMSoftware.KeepSafe.SingleInstance";

    private Mutex? _singleInstance;
    private IAppLog? _log;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var options = AppOptions.Parse(e.Args);
        _log = new FileAppLog(FileAppLog.DefaultDirectory, options.DryRun);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        // Before any window opens, so every colour comes from the right file.
        var highContrast = SystemParameters.HighContrast;
        if (highContrast && !AppTheme.UseHighContrast(Resources))
        {
            _log.Warning("A contrast theme is on, but the contrast colours couldn't be found, so the usual colours are used.");
        }

        var log = _log;
        AppTheme.WatchForChanges(on => log.Info(
            $"A contrast theme was turned {(on ? "on" : "off")}. AM Keep Safe will use it the next time it opens."));

        _singleInstance = new Mutex(initiallyOwned: true, SingleInstanceName, out var isFirstInstance);
        if (!isFirstInstance && options.WeeklyCheck)
        {
            // The person has the app open, so the weekly check steps aside rather than interrupt them.
            _log.Info("The weekly check started while AM Keep Safe was open, so it didn't run this time.");
            _singleInstance.Dispose();
            _singleInstance = null;
            Shutdown();
            return;
        }

        if (!isFirstInstance)
        {
            _log.Info("A second copy was started while AM Keep Safe was already open. Closing the second copy.");
            MessageWindow.Show(
                null,
                "AM Keep Safe is already open",
                "AM Keep Safe is already running. Look for it on the taskbar at the bottom of your screen.");
            _singleInstance.Dispose();
            _singleInstance = null;
            Shutdown();
            return;
        }

        var systemInfo = new WindowsSystemInfo();
        _log.Info($"{AppInfo.ProductName} {AppInfo.Version} started on {systemInfo.WindowsDescription}. " +
                  $"Administrator: {(systemInfo.IsRunningAsAdministrator ? "yes" : "no")}. " +
                  $"Dry run: {(options.DryRun ? "yes, no changes will be made" : "no")}. " +
                  $"Contrast theme: {(highContrast ? "on" : "off")}.");
        if (options.UnknownArguments.Count > 0)
        {
            _log.Warning($"Ignored unrecognised command-line arguments: {string.Join(' ', options.UnknownArguments)}");
        }

        var settings = AppSettings.LoadEmbedded();
        var shell = new WindowsShellLauncher(_log);
        var dialogs = new DialogService();

        var powerShell = new PowerShellRunner(_log);
        var registry = new WindowsRegistryReader();

        // The Browser check reads the browsers of the account the app runs as. Profile files are only read.
        var browserLocations = BrowserLocations.ForCurrentUser();
        var browserPolicies = new BrowserPolicyReader(registry, browserLocations);
        var browserText = BrowserText.LoadEmbedded();
        var account = new RememberedPcContext(new PcContextInfo(powerShell));
        var browsers = new BrowserCheckRunner(
            new ChromiumReader(browserLocations),
            new FirefoxReader(browserLocations),
            browserPolicies,
            account,
            SearchEngineList.LoadEmbedded(),
            KnownBadExtensionList.LoadEmbedded(),
            browserText,
            _log);

        var processes = new WindowsProcessList();
        var remoteTools = RemoteToolList.LoadEmbedded();

        // When another account approved the administrator prompt, apps installed only for the person
        // signed in are read from their own list as well, so neither the check nor Scam help misses them.
        var signedInPerson = new SignedInPersonAppsReader(account, new WindowsAccountAppsReader());
        var checks = SafetyCheckSet.Create(new CheckSources(
            registry,
            processes,
            new WindowsUpdateInfo(powerShell),
            new AntivirusInfo(powerShell),
            new FirewallInfo(powerShell),
            new EncryptionInfo(powerShell),
            new SecureBootTpmInfo(powerShell),
            new Smb1Info(powerShell),
            remoteTools,
            TimeProvider.System,
            browsers,
            account,
            signedInPerson));
        var catalog = CheckCatalog.LoadEmbedded();

        // Everything that changes the PC goes through the fix runner: preview, record, back up, change, check, log.
        var changer = new WindowsSystemChanger(powerShell, registry);
        var journal = new FileUndoJournal(AppPaths.UndoHistory, _log);
        var fixRunner = new FixRunner(changer, journal, _log, TimeProvider.System, options.DryRun, AppPaths.Backups);
        var fixCatalog = FixCatalog.LoadEmbedded();
        var systemDrive = Environment.GetEnvironmentVariable("SystemDrive") ?? "C:";
        var fixes = new FixCoordinator(FixSet.Create(changer, systemDrive, browserPolicies), fixCatalog, fixRunner, dialogs, _log);
        var undo = new UndoViewModel(new UndoService(fixRunner, changer, journal, fixCatalog.Common, _log, TimeProvider.System), fixCatalog.Common, dialogs, shell, _log);

        // Result buttons can move between tabs, so they need the main view model, which is made last.
        MainViewModel? main = null;
        void GoToTab(AppTab tab) => main?.GoToTab(tab);

        var links = new ResultLinks(browserText.PageAddress, GoToTab);
        var safetyRunner = new SafetyCheckRunner(checks, catalog, _log);
        var safetyCheck = new SafetyCheckViewModel(safetyRunner, catalog, shell, dialogs, _log, fixes, links);
        var browserCheck = new BrowserCheckViewModel(browsers, shell, dialogs, _log, fixes, new WindowsBrowserProcesses(_log), GoToTab);

        // Scam help finds remote control apps from the same list as the Safety check, and removes
        // them through the same fix runner. The report is only ever sent by the person's own choice.
        var scamHelp = new ScamHelpViewModel(
            ScamHelpText.LoadEmbedded(),
            new RemoteToolFinder(remoteTools, registry, processes, WindowsSystemChanger.TrustedFolders, signedInPerson),
            shell,
            dialogs,
            _log,
            new ReportOutput(_log),
            new ReportSources(
                () => safetyRunner.LastRun,
                () => browsers.LastReport,
                catalog.StatusLabels,
                settings.ReportEmailOrDefault,
                AppInfo.Version,
                systemInfo.WindowsDescription,
                TimeProvider.System),
            fixes,
            links,
            safetyCheck.RefreshAsync);

        // Checking a licence sends only the key, AM Software's Polar organisation id and a random
        // label for this PC (trust rule 8).
        var polar = settings.Polar ?? new PolarSettings();
        var licence = new LicenceManager(
            new PolarLicenceService(PolarLicenceService.CreateHttpClient(polar), polar),
            new DpapiLicenceStore(AppPaths.Licence),
            _log,
            DeveloperMode.IsOn());
        _log.Info($"Licence: {licence.Current.State}.");
        dialogs.Licence = new LicenceViewModel(licence, dialogs, shell, settings);

        // Pro features. The history and the report stay on this PC (trust rule 8).
        var history = new CheckHistory(new JsonCheckHistoryStore(AppPaths.History, _log), _log);
        var pro = new ProViewModel(
            licence,
            new ProServices(
                history,
                new WindowsWeeklyCheckScheduler(powerShell, _log),
                new WingetOutdatedApps(_log, options.DryRun),
                fixes,
                safetyRunner,
                new ReportOutput(_log),
                TimeProvider.System),
            safetyCheck,
            shell,
            dialogs,
            _log,
            options.DryRun);

        var viewModel = main = new MainViewModel(_log, shell, dialogs, settings, options, safetyCheck, undo, browserCheck, scamHelp, licence, pro);

        if (options.WeeklyCheck)
        {
            // No window unless something new is worth a look. Nothing closes the app until this decides.
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _ = RunWeeklyCheckAsync(licence, safetyRunner, history, safetyCheck, viewModel, dialogs);
            return;
        }

        ShowMainWindow(viewModel);
    }

    private void ShowMainWindow(MainViewModel viewModel)
    {
        var window = new MainWindow { DataContext = viewModel };
        MainWindow = window;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        window.ContentRendered += async (_, _) =>
        {
            _ = viewModel.CheckLicenceInBackground();
            if (viewModel.Pro is { } pro)
            {
                try
                {
                    await pro.LoadAsync();
                }
                catch (Exception ex)
                {
                    _log?.Warning("Couldn't load the Pro tab.", ex);
                }
            }
        };
        window.Show();
    }

    /// <summary>Started by the weekly check's scheduled task with --weekly-check.</summary>
    private async Task RunWeeklyCheckAsync(LicenceManager licence, SafetyCheckRunner runner, CheckHistory history, SafetyCheckViewModel safetyCheck, MainViewModel viewModel, IDialogService dialogs)
    {
        var log = _log!;
        try
        {
            try
            {
                await licence.CheckIfDueAsync();
            }
            catch (Exception ex)
            {
                log.Warning("The licence check didn't finish.", ex);
            }

            var outcome = await WeeklyCheckRun.RunAsync(() => licence.Current.IsPro, runner, history, log);
            if (outcome.Worse.Count == 0)
            {
                Shutdown();
                return;
            }

            if (dialogs.Confirm(ProText.NoticeTitle, ProText.NoticeText(outcome.Worse), ProText.NoticeOpenButton, ProText.NoticeLaterButton))
            {
                log.Info("User opened AM Keep Safe from the weekly check notice.");
                safetyCheck.Show(runner.LastRun!);
                ShowMainWindow(viewModel);
                return;
            }

            log.Info("User chose not to open AM Keep Safe from the weekly check notice.");
            Shutdown();
        }
        catch (Exception ex)
        {
            log.Error("The weekly check failed.", ex);
            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _log?.Info($"{AppInfo.ProductName} closed.");
        if (_singleInstance is not null)
        {
            _singleInstance.ReleaseMutex();
            _singleInstance.Dispose();
        }

        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log?.Error("Something unexpected went wrong.", e.Exception);
        e.Handled = true;
        MessageWindow.Show(
            MainWindow is { IsVisible: true } ? MainWindow : null,
            "Something went wrong",
            "AM Keep Safe ran into a problem it didn't expect. " +
            "The details have been saved in the log, which you can open with \"View log\" at the bottom of the window.");
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e) =>
        _log?.Error("A serious error closed the app.", e.ExceptionObject as Exception);

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        _log?.Error("A background task failed.", e.Exception);
        e.SetObserved();
    }
}
